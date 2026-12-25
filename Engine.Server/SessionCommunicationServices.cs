// <copyright file="SessionCommunicationServices.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using Engine.Protocol;

/// <summary>Session-scoped in-memory chat history and rate limit store.</summary>
internal sealed class SessionCommunicationStore
{
    /// <summary>Maximum retained chat messages per game session.</summary>
    public const int HistoryLimit = 200;

    /// <summary>Maximum chat text length.</summary>
    public const int MaxChatLength = 500;

    /// <summary>Maximum messages per sender per rolling minute.</summary>
    public const int MaxMessagesPerMinute = 20;

    private readonly object gate = new();
    private readonly Dictionary<Guid, List<GameChatMessageEvent>> history = new();
    private readonly Dictionary<Guid, Dictionary<Guid, List<DateTime>>> rate = new();

    /// <summary>Sanitizes chat text by trimming and removing disallowed control characters.</summary>
    /// <param name="text">Raw text.</param>
    /// <returns>Sanitized text.</returns>
    public static string SanitizeText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new System.Text.StringBuilder(text.Length);
        foreach (var ch in text.Trim())
        {
            if (!char.IsControl(ch) || ch is '\n' or '\t')
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Trim();
    }

    /// <summary>Records a message attempt and enforces the per-minute sender rate limit.</summary>
    /// <param name="gameId">Game id.</param>
    /// <param name="senderId">Sender player id.</param>
    /// <param name="now">Current UTC time.</param>
    /// <returns>False when the sender exceeded the rate limit.</returns>
    public bool TryConsumeRate(Guid gameId, Guid senderId, DateTime now)
    {
        lock (this.gate)
        {
            if (!this.rate.TryGetValue(gameId, out var bySender))
            {
                bySender = new Dictionary<Guid, List<DateTime>>();
                this.rate[gameId] = bySender;
            }

            if (!bySender.TryGetValue(senderId, out var timestamps))
            {
                timestamps = new List<DateTime>();
                bySender[senderId] = timestamps;
            }

            timestamps.RemoveAll(t => now - t > TimeSpan.FromMinutes(1));
            if (timestamps.Count >= MaxMessagesPerMinute)
            {
                return false;
            }

            timestamps.Add(now);
            return true;
        }
    }

    /// <summary>Appends a message to the bounded session history.</summary>
    /// <param name="gameId">Game id.</param>
    /// <param name="message">Stamped message.</param>
    public void AddMessage(Guid gameId, GameChatMessageEvent message)
    {
        lock (this.gate)
        {
            if (!this.history.TryGetValue(gameId, out var list))
            {
                list = new List<GameChatMessageEvent>();
                this.history[gameId] = list;
            }

            list.Add(message);
            if (list.Count > HistoryLimit)
            {
                list.RemoveRange(0, list.Count - HistoryLimit);
            }
        }
    }

    /// <summary>Gets history visible to a participant role.</summary>
    /// <param name="gameId">Game id.</param>
    /// <param name="viewerId">Viewer player id.</param>
    /// <param name="viewerIsPlayer">True for Player-role participants, false for spectators.</param>
    /// <returns>Visible messages in chronological order.</returns>
    public IReadOnlyList<GameChatMessageEvent> GetVisibleHistory(Guid gameId, Guid viewerId, bool viewerIsPlayer)
    {
        lock (this.gate)
        {
            if (!this.history.TryGetValue(gameId, out var list))
            {
                return Array.Empty<GameChatMessageEvent>();
            }

            return list.Where(message => IsVisible(message, viewerId, viewerIsPlayer)).ToArray();
        }
    }

    /// <summary>Determines whether a message is visible to a participant.</summary>
    /// <param name="message">Message.</param>
    /// <param name="viewerId">Viewer player id.</param>
    /// <param name="viewerIsPlayer">True for Player-role viewer.</param>
    /// <returns>True when visible.</returns>
    public static bool IsVisible(GameChatMessageEvent message, Guid viewerId, bool viewerIsPlayer)
        => message.Channel switch
        {
            GameChatChannel.System => true,
            GameChatChannel.Party => viewerIsPlayer,
            GameChatChannel.Whisper => message.SenderId == viewerId || message.RecipientId == viewerId,
            _ => false,
        };

    /// <summary>Clears all chat state for an ended session.</summary>
    /// <param name="gameId">Game id.</param>
    public void Clear(Guid gameId)
    {
        lock (this.gate)
        {
            this.history.Remove(gameId);
            this.rate.Remove(gameId);
        }
    }
}

/// <summary>Presence transition result.</summary>
/// <param name="Changed">Whether the visible status changed.</param>
/// <param name="WasDisconnected">Whether the player was previously disconnected.</param>
/// <param name="Previous">Previous status.</param>
/// <param name="Current">Current status.</param>
internal sealed record PresenceTransition(
    bool Changed,
    bool WasDisconnected,
    GamePresenceStatus Previous,
    GamePresenceStatus Current);

/// <summary>Server-authoritative online/away/disconnected presence tracker.</summary>
internal sealed class PresenceTracker
{
    private readonly object gate = new();
    private readonly Dictionary<Guid, PlayerState> states = new();
    private readonly Func<DateTime> clock;

    /// <summary>Initializes a new presence tracker.</summary>
    /// <param name="clock">UTC clock.</param>
    public PresenceTracker(Func<DateTime> clock)
    {
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    /// <summary>Gets or sets the idle threshold before a connected player becomes Away.</summary>
    public TimeSpan AwayThreshold { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Marks a player connection as active.</summary>
    /// <param name="playerId">Player id.</param>
    /// <returns>Presence transition.</returns>
    public PresenceTransition MarkConnected(Guid playerId)
    {
        lock (this.gate)
        {
            var now = this.clock();
            if (!this.states.TryGetValue(playerId, out var state))
            {
                this.states[playerId] = new PlayerState
                {
                    Connected = true,
                    LastActivityUtc = now,
                    LastChangedUtc = now,
                    LastStatus = GamePresenceStatus.Online,
                };
                return new PresenceTransition(true, false, GamePresenceStatus.Disconnected, GamePresenceStatus.Online);
            }

            var previous = state.LastStatus;
            var wasDisconnected = !state.Connected || previous == GamePresenceStatus.Disconnected;
            state.Connected = true;
            state.ManualAway = false;
            state.LastActivityUtc = now;
            state.LastStatus = GamePresenceStatus.Online;
            state.LastChangedUtc = now;
            return new PresenceTransition(previous != GamePresenceStatus.Online || wasDisconnected, wasDisconnected, previous, GamePresenceStatus.Online);
        }
    }

    /// <summary>Marks a player disconnected.</summary>
    /// <param name="playerId">Player id.</param>
    /// <returns>Presence transition.</returns>
    public PresenceTransition MarkDisconnected(Guid playerId)
    {
        lock (this.gate)
        {
            var now = this.clock();
            if (!this.states.TryGetValue(playerId, out var state))
            {
                this.states[playerId] = new PlayerState
                {
                    Connected = false,
                    LastActivityUtc = now,
                    LastChangedUtc = now,
                    LastStatus = GamePresenceStatus.Disconnected,
                };
                return new PresenceTransition(true, false, GamePresenceStatus.Online, GamePresenceStatus.Disconnected);
            }

            var previous = state.LastStatus;
            state.Connected = false;
            state.LastChangedUtc = now;
            state.LastStatus = GamePresenceStatus.Disconnected;
            return new PresenceTransition(previous != GamePresenceStatus.Disconnected, false, previous, GamePresenceStatus.Disconnected);
        }
    }

    /// <summary>Records real gameplay/chat activity, clearing Away/Disconnected override if present.</summary>
    /// <param name="playerId">Player id.</param>
    /// <returns>Presence transition.</returns>
    public PresenceTransition RecordActivity(Guid playerId)
    {
        lock (this.gate)
        {
            var now = this.clock();
            if (!this.states.TryGetValue(playerId, out var state))
            {
                this.states[playerId] = new PlayerState
                {
                    Connected = true,
                    LastActivityUtc = now,
                    LastChangedUtc = now,
                    LastStatus = GamePresenceStatus.Online,
                };
                return new PresenceTransition(true, true, GamePresenceStatus.Disconnected, GamePresenceStatus.Online);
            }

            var previous = state.LastStatus;
            state.Connected = true;
            state.ManualAway = false;
            state.LastActivityUtc = now;
            state.LastStatus = GamePresenceStatus.Online;
            if (previous != GamePresenceStatus.Online)
            {
                state.LastChangedUtc = now;
            }

            return new PresenceTransition(previous != GamePresenceStatus.Online, false, previous, GamePresenceStatus.Online);
        }
    }

    /// <summary>Sets or clears manual Away state.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="away">True to mark Away; false to return Online.</param>
    /// <returns>Presence transition.</returns>
    public PresenceTransition SetManualAway(Guid playerId, bool away)
    {
        lock (this.gate)
        {
            var now = this.clock();
            if (!this.states.TryGetValue(playerId, out var state))
            {
                state = new PlayerState
                {
                    Connected = true,
                    LastActivityUtc = now,
                    LastChangedUtc = now,
                    LastStatus = GamePresenceStatus.Online,
                };
                this.states[playerId] = state;
            }

            var previous = state.LastStatus;
            state.Connected = true;
            if (away)
            {
                state.ManualAway = true;
                state.LastStatus = GamePresenceStatus.Away;
            }
            else
            {
                state.ManualAway = false;
                state.LastActivityUtc = now;
                state.LastStatus = GamePresenceStatus.Online;
            }

            if (previous != state.LastStatus)
            {
                state.LastChangedUtc = now;
            }

            return new PresenceTransition(previous != state.LastStatus, previous == GamePresenceStatus.Disconnected, previous, state.LastStatus);
        }
    }

    /// <summary>Gets the current presence status for a player.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="fallbackOnline">Fallback when no tracker state exists.</param>
    /// <returns>Presence status.</returns>
    public GamePresenceStatus GetStatus(Guid playerId, bool? fallbackOnline = null)
    {
        lock (this.gate)
        {
            return this.GetStatusLocked(playerId, fallbackOnline);
        }
    }

    /// <summary>Recomputes all connected players and returns status transitions (e.g., idle to Away).</summary>
    /// <returns>Presence transitions keyed by player id.</returns>
    public IReadOnlyList<(Guid PlayerId, PresenceTransition Transition)> RefreshStatuses()
    {
        lock (this.gate)
        {
            var now = this.clock();
            var result = new List<(Guid, PresenceTransition)>();
            foreach (var pair in this.states)
            {
                var state = pair.Value;
                if (!state.Connected)
                {
                    continue;
                }

                var previous = state.LastStatus;
                var current = state.ManualAway || now - state.LastActivityUtc >= this.AwayThreshold
                    ? GamePresenceStatus.Away
                    : GamePresenceStatus.Online;
                if (current == previous)
                {
                    continue;
                }

                state.LastStatus = current;
                state.LastChangedUtc = now;
                result.Add((pair.Key, new PresenceTransition(true, false, previous, current)));
            }

            return result;
        }
    }

    /// <summary>Gets the last activity timestamp for a player, when tracked.</summary>
    /// <param name="playerId">Player id.</param>
    /// <returns>UTC timestamp or null.</returns>
    public DateTime? GetLastActivityUtc(Guid playerId)
    {
        lock (this.gate)
        {
            return this.states.TryGetValue(playerId, out var state) ? state.LastActivityUtc : null;
        }
    }

    private GamePresenceStatus GetStatusLocked(Guid playerId, bool? fallbackOnline)
    {
        if (!this.states.TryGetValue(playerId, out var state))
        {
            return fallbackOnline == false ? GamePresenceStatus.Disconnected : GamePresenceStatus.Online;
        }

        if (!state.Connected)
        {
            return GamePresenceStatus.Disconnected;
        }

        var now = this.clock();
        if (state.ManualAway || now - state.LastActivityUtc >= this.AwayThreshold)
        {
            return GamePresenceStatus.Away;
        }

        return GamePresenceStatus.Online;
    }

    private sealed class PlayerState
    {
        public bool Connected { get; set; }

        public DateTime LastActivityUtc { get; set; }

        public bool ManualAway { get; set; }

        public DateTime LastChangedUtc { get; set; }

        public GamePresenceStatus LastStatus { get; set; } = GamePresenceStatus.Online;
    }
}

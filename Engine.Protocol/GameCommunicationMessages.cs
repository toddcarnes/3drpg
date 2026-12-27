// <copyright file="GameCommunicationMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>In-game chat channel.</summary>
public enum GameChatChannel
{
    /// <summary>Player-role party chat.</summary>
    Party = 0,

    /// <summary>Direct member-to-member whisper.</summary>
    Whisper = 1,

    /// <summary>Server-authored system notice.</summary>
    System = 2,
}

/// <summary>Presence status for session and lobby participants.</summary>
public enum GamePresenceStatus
{
    /// <summary>Connected and recently active.</summary>
    Online = 0,

    /// <summary>Connected but idle or manually away.</summary>
    Away = 1,

    /// <summary>Disconnected within the rejoin grace period.</summary>
    Disconnected = 2,

    /// <summary>Client-local state while attempting to reconnect.</summary>
    Reconnecting = 3,
}

/// <summary>Request sending an in-game chat message.</summary>
[MessagePackObject]
public sealed class GameChatRequest
{
    /// <summary>Gets or sets sender player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets target channel.</summary>
    [Key(2)]
    public GameChatChannel Channel { get; set; } = GameChatChannel.Party;

    /// <summary>Gets or sets whisper recipient display name when Channel is Whisper.</summary>
    [Key(3)]
    public string? RecipientName { get; set; }

    /// <summary>Gets or sets message text.</summary>
    [Key(4)]
    public string Text { get; set; } = string.Empty;

    /// <summary>Gets or sets optional in-character language id; recipients who do not know it see an unintelligible notice.</summary>
    [Key(5)]
    public string? LanguageId { get; set; }
}

/// <summary>Stamped in-game chat message event.</summary>
[MessagePackObject]
public sealed class GameChatMessageEvent
{
    /// <summary>Gets or sets unique message id.</summary>
    [Key(0)]
    public Guid MessageId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets sender player id (empty for system messages).</summary>
    [Key(2)]
    public Guid SenderId { get; set; }

    /// <summary>Gets or sets sender display name.</summary>
    [Key(3)]
    public string SenderName { get; set; } = string.Empty;

    /// <summary>Gets or sets sender role int value (Player=0, Spectator=1, System=2).</summary>
    [Key(4)]
    public int SenderRole { get; set; }

    /// <summary>Gets or sets channel.</summary>
    [Key(5)]
    public GameChatChannel Channel { get; set; } = GameChatChannel.Party;

    /// <summary>Gets or sets whisper recipient player id when applicable.</summary>
    [Key(6)]
    public Guid? RecipientId { get; set; }

    /// <summary>Gets or sets whisper recipient display name when applicable.</summary>
    [Key(7)]
    public string? RecipientName { get; set; }

    /// <summary>Gets or sets sanitized message text.</summary>
    [Key(8)]
    public string Text { get; set; } = string.Empty;

    /// <summary>Gets or sets game elapsed seconds.</summary>
    [Key(9)]
    public long GameElapsedSeconds { get; set; }

    /// <summary>Gets or sets server UTC timestamp ticks.</summary>
    [Key(10)]
    public long TimestampUtcTicks { get; set; }

    /// <summary>Gets or sets whether this is a server-authored system notice.</summary>
    [Key(11)]
    public bool IsSystem { get; set; }

    /// <summary>Gets or sets optional language id used for this message.</summary>
    [Key(12)]
    public string? LanguageId { get; set; }

    /// <summary>Gets or sets optional display name of the language used for this message.</summary>
    [Key(13)]
    public string? LanguageName { get; set; }
}

/// <summary>Request fetching visible in-game chat history.</summary>
[MessagePackObject]
public sealed class GetGameChatRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Response carrying chat history visible to the requesting participant.</summary>
[MessagePackObject]
public sealed class GameChatHistoryResponse
{
    /// <summary>Gets or sets visible messages in chronological order.</summary>
    [Key(0)]
    public GameChatMessageEvent[] Messages { get; set; } = Array.Empty<GameChatMessageEvent>();
}

/// <summary>Request toggling manual Away presence.</summary>
[MessagePackObject]
public sealed class SetPresenceRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets whether the player should be marked Away.</summary>
    [Key(2)]
    public bool Away { get; set; }
}

/// <summary>Presence update response/event.</summary>
[MessagePackObject]
public sealed class GamePresenceUpdatedEvent
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id when applicable.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets display name.</summary>
    [Key(2)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets resulting presence status.</summary>
    [Key(3)]
    public GamePresenceStatus PresenceStatus { get; set; } = GamePresenceStatus.Online;

    /// <summary>Gets or sets update UTC ticks.</summary>
    [Key(4)]
    public long UpdatedAtTicks { get; set; }
}

/// <summary>Lightweight connection latency probe request.</summary>
[MessagePackObject]
public sealed class PingRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets optional game id when probing during a session.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets client UTC ticks at send time.</summary>
    [Key(2)]
    public long ClientUtcTicks { get; set; }
}

/// <summary>Connection latency probe response.</summary>
[MessagePackObject]
public sealed class PingResponse
{
    /// <summary>Gets or sets echoing player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets echoed client UTC ticks.</summary>
    [Key(1)]
    public long ClientUtcTicks { get; set; }

    /// <summary>Gets or sets server UTC ticks at response time.</summary>
    [Key(2)]
    public long ServerUtcTicks { get; set; }
}

/// <summary>One session actor with role and presence status.</summary>
[MessagePackObject]
public sealed class GameSessionParticipantMessage
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets participant role int value (Player=0, Spectator=1).</summary>
    [Key(2)]
    public int Role { get; set; }

    /// <summary>Gets or sets presence status.</summary>
    [Key(3)]
    public GamePresenceStatus PresenceStatus { get; set; } = GamePresenceStatus.Online;

    /// <summary>Gets or sets whether this participant is the lobby host.</summary>
    [Key(4)]
    public bool IsHost { get; set; }
}

// <copyright file="CommunicationExperience.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>Parsed chat input command.</summary>
internal enum ChatInputKind
{
    /// <summary>Blank/cancelled input.</summary>
    Cancel,

    /// <summary>Send Party message.</summary>
    SendParty,

    /// <summary>Send direct Whisper message.</summary>
    SendWhisper,

    /// <summary>Show chat command help locally.</summary>
    Help,

    /// <summary>Set manual Away presence.</summary>
    SetAway,

    /// <summary>Return to Online presence.</summary>
    SetBack,

    /// <summary>Set or clear the in-character chat language mode.</summary>
    SetLanguage,

    /// <summary>Invalid chat command/text.</summary>
    Error,
}

/// <summary>Parsed chat input command.</summary>
/// <param name="Kind">Command kind.</param>
/// <param name="RecipientName">Whisper recipient display name.</param>
/// <param name="Text">Message text or language argument.</param>
/// <param name="Error">Validation error message.</param>
internal readonly record struct ChatInputCommand(
    ChatInputKind Kind,
    string? RecipientName = null,
    string Text = "",
    string? Error = null);

/// <summary>Pure helpers for in-game chat formatting, presence labels, latency badges, and chat input parsing.</summary>
internal static class CommunicationExperience
{
    /// <summary>Formats a presence status label.</summary>
    /// <param name="status">Presence status.</param>
    /// <returns>Display label.</returns>
    public static string FormatPresence(GamePresenceStatus status) => status switch
    {
        GamePresenceStatus.Online => "Online",
        GamePresenceStatus.Away => "Away",
        GamePresenceStatus.Disconnected => "Disconnected",
        GamePresenceStatus.Reconnecting => "Reconnecting",
        _ => status.ToString(),
    };

    /// <summary>Gets the color name for a presence status.</summary>
    /// <param name="status">Presence status.</param>
    /// <returns>Spectre color name.</returns>
    public static string GetPresenceColor(GamePresenceStatus status) => status switch
    {
        GamePresenceStatus.Online => "green",
        GamePresenceStatus.Away => "yellow",
        GamePresenceStatus.Disconnected => "red",
        GamePresenceStatus.Reconnecting => "yellow",
        _ => "grey",
    };

    /// <summary>Gets the connection quality label for a latency sample.</summary>
    /// <param name="latencyMs">Round-trip latency in milliseconds.</param>
    /// <returns>Good/Fair/Poor label.</returns>
    public static string GetQualityLabel(int latencyMs) => latencyMs switch
    {
        <= 100 => "Good",
        <= 250 => "Fair",
        _ => "Poor",
    };

    /// <summary>Formats the compact network badge.</summary>
    /// <param name="latencyMs">Last measured latency, or null when unavailable.</param>
    /// <param name="reconnecting">True while reconnecting.</param>
    /// <param name="lost">True when connection is considered lost.</param>
    /// <returns>Plain badge text.</returns>
    public static string FormatNetBadge(int? latencyMs, bool reconnecting = false, bool lost = false)
    {
        if (reconnecting)
        {
            return "Net: Reconnecting...";
        }

        if (lost)
        {
            return "Net: Lost";
        }

        return latencyMs is { } ms
            ? $"Net: {ms}ms {GetQualityLabel(ms)}"
            : "Net: --";
    }

    /// <summary>Gets the color name for a network badge.</summary>
    /// <param name="latencyMs">Last measured latency, or null when unavailable.</param>
    /// <param name="reconnecting">True while reconnecting.</param>
    /// <param name="lost">True when connection is considered lost.</param>
    /// <returns>Spectre color name.</returns>
    public static string GetNetColor(int? latencyMs, bool reconnecting = false, bool lost = false)
    {
        if (reconnecting || lost)
        {
            return reconnecting ? "yellow" : "red";
        }

        return latencyMs switch
        {
            null => "grey",
            <= 100 => "green",
            <= 250 => "yellow",
            _ => "red",
        };
    }

    /// <summary>Formats the network badge as Spectre markup.</summary>
    /// <param name="latencyMs">Last measured latency, or null when unavailable.</param>
    /// <param name="reconnecting">True while reconnecting.</param>
    /// <param name="lost">True when connection is considered lost.</param>
    /// <returns>Markup string.</returns>
    public static string FormatNetMarkup(int? latencyMs, bool reconnecting = false, bool lost = false)
        => $"[{GetNetColor(latencyMs, reconnecting, lost)}]{FormatNetBadge(latencyMs, reconnecting, lost)}[/]";

    /// <summary>Formats one chat message line with channel tags.</summary>
    /// <param name="message">Chat message.</param>
    /// <param name="selfPlayerId">Local player id for whisper direction.</param>
    /// <returns>Plain display line.</returns>
    public static string FormatChatLine(GameChatMessageEvent message, Guid selfPlayerId)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.IsSystem || message.Channel == GameChatChannel.System)
        {
            return $"[System] {message.Text}";
        }

        var languagePrefix = string.IsNullOrWhiteSpace(message.LanguageName)
            ? string.Empty
            : $"[{message.LanguageName}] ";
        if (message.Channel == GameChatChannel.Whisper)
        {
            return message.SenderId == selfPlayerId
                ? $"[Whisper -> {message.RecipientName ?? "?"}] {languagePrefix}{message.Text}"
                : $"[Whisper from {message.SenderName}] {languagePrefix}{message.Text}";
        }

        return $"[Party] {message.SenderName}: {languagePrefix}{message.Text}";
    }

    /// <summary>Gets the color name for a chat line.</summary>
    /// <param name="message">Chat message.</param>
    /// <returns>Spectre color name.</returns>
    public static string GetChatColor(GameChatMessageEvent message)
        => message.IsSystem || message.Channel == GameChatChannel.System
            ? "grey"
            : message.Channel == GameChatChannel.Whisper ? "magenta" : "cyan";

    /// <summary>Formats the LOG panel header with unread chat count.</summary>
    /// <param name="unreadChatCount">Unread chat count.</param>
    /// <returns>Panel header text.</returns>
    public static string BuildLogHeader(int unreadChatCount)
        => unreadChatCount > 0 ? $"LOG ({unreadChatCount} unread chat)" : "LOG";

    /// <summary>Formats a session roster display line.</summary>
    /// <param name="participant">Session participant.</param>
    /// <returns>Plain display line.</returns>
    public static string FormatParticipantLine(GameSessionParticipantMessage participant)
    {
        ArgumentNullException.ThrowIfNull(participant);
        var role = participant.Role == 0 ? "Player" : "Spectator";
        var hostTag = participant.IsHost ? " [Host]" : string.Empty;
        return $"{participant.DisplayName}{hostTag} ({role}) - {FormatPresence(participant.PresenceStatus)}";
    }

    /// <summary>Builds compact session roster lines for party/observer panels.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <returns>Plain roster lines.</returns>
    public static IReadOnlyList<string> BuildSessionRosterLines(GameSnapshotResponse snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return (snapshot.SessionParticipants ?? Array.Empty<GameSessionParticipantMessage>())
            .Select(FormatParticipantLine)
            .ToArray();
    }

    /// <summary>Formats a lobby member presence status.</summary>
    /// <param name="member">Lobby member DTO.</param>
    /// <returns>Plain status label.</returns>
    public static string FormatLobbyMemberStatus(LobbyMemberMessage member)
    {
        ArgumentNullException.ThrowIfNull(member);
        var status = member.PresenceStatus;
        if (!member.IsOnline && status == GamePresenceStatus.Online)
        {
            status = GamePresenceStatus.Disconnected;
        }

        return FormatPresence(status);
    }

    /// <summary>Builds local chat command help lines.</summary>
    /// <returns>Help lines.</returns>
    public static IReadOnlyList<string> BuildChatHelpLines() => new[]
    {
        "Chat commands:",
        "  /p <text> or plain text - Party channel",
        "  /w <display name> <text> - direct Whisper",
        "  /language <language id|off> - set or clear in-character chat language mode",
        "  /away - set Away presence",
        "  /back - return to Online presence",
        "  /help - show this help",
        "  Enter sends; Esc or blank cancels.",
    };

    /// <summary>Parses chat prompt input into a command.</summary>
    /// <param name="raw">Raw prompt input.</param>
    /// <param name="participantNames">Optional session display names for multi-word whisper targeting.</param>
    /// <returns>Parsed command.</returns>
    public static ChatInputCommand ParseChatInput(string? raw, IReadOnlyList<string>? participantNames = null)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new ChatInputCommand(ChatInputKind.Cancel);
        }

        var trimmed = raw.Trim();
        if (!trimmed.StartsWith('/'))
        {
            return new ChatInputCommand(ChatInputKind.SendParty, Text: trimmed);
        }

        var split = trimmed.IndexOf(' ');
        var command = (split < 0 ? trimmed : trimmed[..split]).ToLowerInvariant();
        var rest = split < 0 ? string.Empty : trimmed[(split + 1)..].Trim();
        switch (command)
        {
            case "/help":
                return new ChatInputCommand(ChatInputKind.Help);
            case "/away":
                return new ChatInputCommand(ChatInputKind.SetAway);
            case "/back":
                return new ChatInputCommand(ChatInputKind.SetBack);
            case "/language":
            case "/lang":
                return rest.Length == 0
                    ? new ChatInputCommand(ChatInputKind.Error, Error: "Usage: /language <language id|off>.")
                    : new ChatInputCommand(ChatInputKind.SetLanguage, Text: rest);
            case "/p":
            case "/party":
                return rest.Length == 0
                    ? new ChatInputCommand(ChatInputKind.Error, Error: "Party message cannot be empty.")
                    : new ChatInputCommand(ChatInputKind.SendParty, Text: rest);
            case "/w":
            case "/whisper":
                {
                    if (rest.Length == 0)
                    {
                        return new ChatInputCommand(ChatInputKind.Error, Error: "Usage: /w <display name> <message>.");
                    }

                    var (target, text) = SplitWhisper(rest, participantNames);
                    if (target.Length == 0 || text.Length == 0)
                    {
                        return new ChatInputCommand(ChatInputKind.Error, Error: "Usage: /w <display name> <message>.");
                    }

                    return new ChatInputCommand(ChatInputKind.SendWhisper, target, text);
                }

            default:
                return new ChatInputCommand(ChatInputKind.Error, Error: $"Unknown chat command '{command}'. Use /help.");
        }
    }

    private static (string Target, string Text) SplitWhisper(string rest, IReadOnlyList<string>? participantNames)
    {
        if (participantNames is not null)
        {
            var bestMatch = participantNames
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Where(name => rest.Length > name.Length &&
                               rest.StartsWith(name, StringComparison.OrdinalIgnoreCase) &&
                               char.IsWhiteSpace(rest[name.Length]))
                .OrderByDescending(name => name.Length)
                .FirstOrDefault();
            if (bestMatch is not null)
            {
                return (bestMatch, rest[bestMatch.Length..].Trim());
            }
        }

        var space = rest.IndexOf(' ');
        if (space <= 0)
        {
            return (rest, string.Empty);
        }

        return (rest[..space], rest[(space + 1)..].Trim());
    }
}

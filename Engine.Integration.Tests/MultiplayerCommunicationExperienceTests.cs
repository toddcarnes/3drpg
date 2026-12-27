// <copyright file="MultiplayerCommunicationExperienceTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Integration.Tests;

using Engine.Protocol;
using UI.TUI;
using Xunit;

/// <summary>Tests for chat parsing/formatting, presence labels, latency badges, unread headers, and reconnect helpers.</summary>
public sealed class MultiplayerCommunicationExperienceTests
{
    [Fact]
    public void ChatInputParsing_HandlesCommandsWhispersAndErrors()
    {
        Assert.Equal(ChatInputKind.Cancel, CommunicationExperience.ParseChatInput("   ").Kind);
        var plain = CommunicationExperience.ParseChatInput("  hello party  ");
        Assert.Equal(ChatInputKind.SendParty, plain.Kind);
        Assert.Equal("hello party", plain.Text);
        Assert.Equal(ChatInputKind.SendParty, CommunicationExperience.ParseChatInput("/p slash party").Kind);
        Assert.Equal("slash party", CommunicationExperience.ParseChatInput("/p slash party").Text);
        Assert.Equal(ChatInputKind.Help, CommunicationExperience.ParseChatInput("/help").Kind);
        Assert.Equal(ChatInputKind.SetAway, CommunicationExperience.ParseChatInput("/away").Kind);
        Assert.Equal(ChatInputKind.SetBack, CommunicationExperience.ParseChatInput("/back").Kind);
        var language = CommunicationExperience.ParseChatInput("/language elvish");
        Assert.Equal(ChatInputKind.SetLanguage, language.Kind);
        Assert.Equal("elvish", language.Text);
        Assert.Equal(ChatInputKind.SetLanguage, CommunicationExperience.ParseChatInput("/lang off").Kind);
        Assert.Equal(ChatInputKind.Error, CommunicationExperience.ParseChatInput("/language").Kind);
        Assert.Contains("/language", string.Join('\n', CommunicationExperience.BuildChatHelpLines()), StringComparison.Ordinal);

        var simpleWhisper = CommunicationExperience.ParseChatInput("/w Mira secret");
        Assert.Equal(ChatInputKind.SendWhisper, simpleWhisper.Kind);
        Assert.Equal("Mira", simpleWhisper.RecipientName);
        Assert.Equal("secret", simpleWhisper.Text);

        var spacedWhisper = CommunicationExperience.ParseChatInput(
            "/w Mira Voss multi word secret",
            new[] { "Mira", "Mira Voss" });
        Assert.Equal(ChatInputKind.SendWhisper, spacedWhisper.Kind);
        Assert.Equal("Mira Voss", spacedWhisper.RecipientName);
        Assert.Equal("multi word secret", spacedWhisper.Text);

        Assert.Equal(ChatInputKind.Error, CommunicationExperience.ParseChatInput("/p ").Kind);
        Assert.Equal(ChatInputKind.Error, CommunicationExperience.ParseChatInput("/w Mira").Kind);
        Assert.Equal(ChatInputKind.Error, CommunicationExperience.ParseChatInput("/unknown").Kind);
        Assert.Contains("Usage:", CommunicationExperience.ParseChatInput("/w").Error!, StringComparison.Ordinal);
        Assert.Contains("Unknown chat command", CommunicationExperience.ParseChatInput("/nope x").Error!, StringComparison.Ordinal);
    }

    [Fact]
    public void ChatFormatting_UsesChannelTagsDirectionAndUnreadHeader()
    {
        var self = Guid.NewGuid();
        var other = Guid.NewGuid();
        var party = new GameChatMessageEvent
        {
            SenderId = other,
            SenderName = "Mira",
            Channel = GameChatChannel.Party,
            Text = "hello",
        };
        Assert.Equal("[Party] Mira: hello", CommunicationExperience.FormatChatLine(party, self));
        Assert.Equal("cyan", CommunicationExperience.GetChatColor(party));

        var languageParty = new GameChatMessageEvent
        {
            SenderId = other,
            SenderName = "Mira",
            Channel = GameChatChannel.Party,
            Text = "(you do not understand Elvish)",
            LanguageId = "elvish",
            LanguageName = "Elvish",
        };
        Assert.Equal("[Party] Mira: [Elvish] (you do not understand Elvish)", CommunicationExperience.FormatChatLine(languageParty, self));

        Assert.False(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.Ping));
        Assert.False(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.SaveStatus));
        Assert.True(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.Snapshot));
        Assert.True(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.Chat));
        Assert.True(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.SaveFailure));

        var outgoing = new GameChatMessageEvent
        {
            SenderId = self,
            SenderName = "Aria",
            Channel = GameChatChannel.Whisper,
            RecipientId = other,
            RecipientName = "Mira",
            Text = "psst",
        };
        Assert.Equal("[Whisper -> Mira] psst", CommunicationExperience.FormatChatLine(outgoing, self));
        Assert.Equal("magenta", CommunicationExperience.GetChatColor(outgoing));
        var incoming = new GameChatMessageEvent
        {
            SenderId = other,
            SenderName = "Mira",
            Channel = GameChatChannel.Whisper,
            RecipientId = self,
            RecipientName = "Aria",
            Text = "psst",
        };
        Assert.Equal("[Whisper from Mira] psst", CommunicationExperience.FormatChatLine(incoming, self));

        var system = new GameChatMessageEvent { Channel = GameChatChannel.System, Text = "Mira connected.", IsSystem = true };
        Assert.Equal("[System] Mira connected.", CommunicationExperience.FormatChatLine(system, self));
        Assert.Equal("grey", CommunicationExperience.GetChatColor(system));

        Assert.Equal("LOG", CommunicationExperience.BuildLogHeader(0));
        Assert.Equal("LOG (3 unread chat)", CommunicationExperience.BuildLogHeader(3));
        Assert.Contains("/w <display name> <text>", string.Join('\n', CommunicationExperience.BuildChatHelpLines()), StringComparison.Ordinal);
    }

    [Fact]
    public void PresenceAndLatencyFormatting_ExposeQualityAndRoster()
    {
        Assert.Equal("Good", CommunicationExperience.GetQualityLabel(100));
        Assert.Equal("Fair", CommunicationExperience.GetQualityLabel(101));
        Assert.Equal("Fair", CommunicationExperience.GetQualityLabel(250));
        Assert.Equal("Poor", CommunicationExperience.GetQualityLabel(251));
        Assert.Equal("Net: 42ms Good", CommunicationExperience.FormatNetBadge(42));
        Assert.Equal("Net: 180ms Fair", CommunicationExperience.FormatNetBadge(180));
        Assert.Equal("Net: 400ms Poor", CommunicationExperience.FormatNetBadge(400));
        Assert.Equal("Net: Reconnecting...", CommunicationExperience.FormatNetBadge(50, reconnecting: true));
        Assert.Equal("Net: Lost", CommunicationExperience.FormatNetBadge(null, lost: true));
        Assert.Equal("Net: --", CommunicationExperience.FormatNetBadge(null));
        Assert.Contains("[green]", CommunicationExperience.FormatNetMarkup(42), StringComparison.Ordinal);

        Assert.Equal("Online", CommunicationExperience.FormatPresence(GamePresenceStatus.Online));
        Assert.Equal("Away", CommunicationExperience.FormatPresence(GamePresenceStatus.Away));
        Assert.Equal("Disconnected", CommunicationExperience.FormatPresence(GamePresenceStatus.Disconnected));
        Assert.Equal("Reconnecting", CommunicationExperience.FormatPresence(GamePresenceStatus.Reconnecting));

        var snapshot = new GameSnapshotResponse
        {
            SessionParticipants = new[]
            {
                new GameSessionParticipantMessage
                {
                    PlayerId = Guid.NewGuid(),
                    DisplayName = "Aria",
                    Role = 0,
                    PresenceStatus = GamePresenceStatus.Online,
                    IsHost = true,
                },
                new GameSessionParticipantMessage
                {
                    PlayerId = Guid.NewGuid(),
                    DisplayName = "Watcher",
                    Role = 1,
                    PresenceStatus = GamePresenceStatus.Disconnected,
                },
            },
        };
        var roster = CommunicationExperience.BuildSessionRosterLines(snapshot);
        Assert.Equal(2, roster.Count);
        Assert.Equal("Aria [Host] (Player) - Online", roster[0]);
        Assert.Equal("Watcher (Spectator) - Disconnected", roster[1]);
        Assert.Equal("Disconnected", CommunicationExperience.FormatLobbyMemberStatus(new LobbyMemberMessage
        {
            DisplayName = "Aria",
            IsOnline = false,
            PresenceStatus = GamePresenceStatus.Online,
        }));
        Assert.Equal("Away", CommunicationExperience.FormatLobbyMemberStatus(new LobbyMemberMessage
        {
            DisplayName = "Aria",
            IsOnline = true,
            PresenceStatus = GamePresenceStatus.Away,
        }));
    }

    [Fact]
    public void KeyBindings_AndRecoveryHelpers_SupportChatAndBoundedReconnect()
    {
        var bindings = new KeyBindingSet();
        Assert.Equal("/", bindings.FormatKey(KeyActions.OpenChat));
        Assert.Contains("Chat", string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.LocalScene, bindings)), StringComparison.Ordinal);

        Assert.Equal(3, TuiRecovery.AutoReconnectAttempts);
        Assert.Equal(TimeSpan.FromSeconds(1), TuiRecovery.GetAutoReconnectDelay(1));
        Assert.Equal(TimeSpan.FromSeconds(2), TuiRecovery.GetAutoReconnectDelay(2));
        Assert.Equal(TimeSpan.FromSeconds(4), TuiRecovery.GetAutoReconnectDelay(3));
        Assert.True(TuiRecovery.ShouldAutoReconnect(inActiveGame: true, inLobby: false, hasCredentials: true));
        Assert.True(TuiRecovery.ShouldAutoReconnect(inActiveGame: false, inLobby: true, hasCredentials: true));
        Assert.False(TuiRecovery.ShouldAutoReconnect(inActiveGame: true, inLobby: false, hasCredentials: false));
        Assert.False(TuiRecovery.ShouldAutoReconnect(inActiveGame: false, inLobby: false, hasCredentials: true));
        Assert.Equal("Reconnecting... (attempt 2/3)", TuiRecovery.DescribeAutoReconnect(2));
    }
}

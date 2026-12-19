namespace Engine.Server.Tests;

using Engine.Core.Domain;
using Xunit;

public sealed class LobbyServiceTests
{
    [Fact]
    public void CreateJoinListAndLeave_ManageTransientLobbies()
    {
        var service = new LobbyService();
        var host = Guid.NewGuid();
        var created = service.CreateLobby(host, "Host", new LobbySettings("Open Table"));
        Assert.True(created.Success, created.Error);
        var lobbyId = created.Lobby!.LobbyId;
        var code = created.Lobby.JoinCode;
        Assert.Equal(1, service.LobbyCount);
        Assert.Single(service.ListPublicLobbies());
        Assert.Equal(lobbyId, service.GetLobbyByCode(code)!.LobbyId);

        var player = Guid.NewGuid();
        var joined = service.JoinLobbyByCode(code, player, "Player", LobbyRole.Player);
        Assert.True(joined.Success, joined.Error);
        Assert.Equal(2, joined.Lobby!.Members.Count);
        Assert.Equal(2, service.GetLobby(lobbyId)!.Players.Count);

        var closed = service.LeaveLobby(lobbyId, host);
        Assert.True(closed.Success);
        Assert.True(closed.Lobby!.Members.Single(m => m.PlayerId == player).IsHost);

        var privateLobby = service.CreateLobby(Guid.NewGuid(), "PrivateHost", new LobbySettings("Hidden", LobbyVisibility.Private, Password: "pw"));
        Assert.True(privateLobby.Success);
        Assert.Single(service.ListPublicLobbies());
        Assert.False(service.JoinLobby(privateLobby.Lobby!.LobbyId, Guid.NewGuid(), "Wrong", LobbyRole.Spectator).Success);
        Assert.True(service.JoinLobby(privateLobby.Lobby.LobbyId, Guid.NewGuid(), "Right", LobbyRole.Spectator, "pw").Success);

        var invited = Guid.NewGuid();
        Assert.True(service.InvitePlayer(lobbyId, player, invited).Success);
        var friendLobby = service.CreateLobby(Guid.NewGuid(), "FriendHost", new LobbySettings("Friends", LobbyVisibility.FriendsOrInvite));
        Assert.False(service.JoinLobby(friendLobby.Lobby!.LobbyId, invited, "Invitee", LobbyRole.Player).Success);
        Assert.True(service.InvitePlayer(friendLobby.Lobby.LobbyId, friendLobby.Lobby.Members[0].PlayerId, invited).Success);
        Assert.True(service.JoinLobby(friendLobby.Lobby.LobbyId, invited, "Invitee", LobbyRole.Player).Success);
    }

    [Fact]
    public void DisconnectGraceAndExpiry_MigrateHostOrRemoveMembers()
    {
        var now = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        var service = new LobbyService(TimeSpan.FromSeconds(60), () => now);
        var host = Guid.NewGuid();
        var second = Guid.NewGuid();
        var created = service.CreateLobby(host, "Host");
        var lobbyId = created.Lobby!.LobbyId;
        service.JoinLobby(lobbyId, second, "Second", LobbyRole.Player);

        var offline = service.DisconnectMember(second);
        Assert.True(offline.Success);
        Assert.False(offline.Lobby!.Members.Single(m => m.PlayerId == second).IsOnline);
        Assert.Empty(service.ExpireDisconnectedMembers(now.AddSeconds(30)));
        var reconnect = service.ReconnectMember(second);
        Assert.True(reconnect.Success);
        Assert.True(reconnect.Lobby!.Members.Single(m => m.PlayerId == second).IsOnline);
        Assert.Empty(service.ExpireDisconnectedMembers(now.AddSeconds(120)));

        service.DisconnectMember(second);
        var expired = service.ExpireDisconnectedMembers(now.AddSeconds(61));
        Assert.Single(expired);
        Assert.DoesNotContain(service.GetLobby(lobbyId)!.Members, m => m.PlayerId == second);

        service.JoinLobby(lobbyId, Guid.NewGuid(), "Third", LobbyRole.Player);
        service.DisconnectMember(host);
        var hostExpired = service.ExpireDisconnectedMembers(now.AddSeconds(200));
        Assert.Single(hostExpired);
        Assert.NotNull(hostExpired[0].Lobby);
        Assert.True(hostExpired[0].Lobby!.Members.Single(m => m.Role == LobbyRole.Player).IsHost);
    }

    [Fact]
    public void StartGame_RolesReadyStagingAndSpectatorFollowWork()
    {
        var sessionFactoryCalls = 0;
        var service = new LobbyService(sessionFactory: _ =>
        {
            sessionFactoryCalls++;
            return null;
        });
        var host = Guid.NewGuid();
        var second = Guid.NewGuid();
        var created = service.CreateLobby(host, "Host", new LobbySettings("Campaign"));
        var lobbyId = created.Lobby!.LobbyId;
        service.JoinLobby(lobbyId, second, "Second", LobbyRole.Player);
        var spectator = Guid.NewGuid();
        service.JoinLobby(lobbyId, spectator, "Spectator", LobbyRole.Spectator);
        var char1 = Guid.NewGuid();
        var char2 = Guid.NewGuid();
        Assert.True(service.AssignCharacter(lobbyId, host, host, char1).Success);
        Assert.True(service.AssignCharacter(lobbyId, second, second, char2).Success);
        Assert.False(service.StartGame(lobbyId, host).Success);
        Assert.True(service.SetReady(lobbyId, host, true).Success);
        Assert.True(service.SetReady(lobbyId, second, true).Success);
        Assert.False(service.StartGame(lobbyId, second).Success);

        var started = service.StartGame(lobbyId, host, new[] { char1, char2 });
        Assert.True(started.Success, started.Error);
        Assert.Equal(LobbyStatus.InGame, started.Lobby!.Status);
        Assert.Equal(1, sessionFactoryCalls);

        Assert.True(service.JoinLobby(lobbyId, Guid.NewGuid(), "LateSpec", LobbyRole.Spectator).Success);
        Assert.False(service.JoinLobby(lobbyId, Guid.NewGuid(), "LatePlayer", LobbyRole.Player).Success);
        Assert.False(service.SetFollowTarget(lobbyId, spectator, spectator, Guid.NewGuid()).Success);
        Assert.True(service.SetFollowTarget(lobbyId, spectator, spectator, char2).Success);
        Assert.True(service.SetFollowTarget(lobbyId, host, spectator, null).Success);

        var lobbyOnly = Guid.NewGuid();
        Assert.True(service.JoinLobby(lobbyId, lobbyOnly, "LobbyOnly", LobbyRole.LobbyOnly).Success);
        Assert.True(service.SetRole(lobbyId, lobbyOnly, lobbyOnly, LobbyRole.Spectator).Success);
    }

    [Fact]
    public void KickBanAndSettingsUpdates_UseHostAuthority()
    {
        var service = new LobbyService();
        var host = Guid.NewGuid();
        var member = Guid.NewGuid();
        var created = service.CreateLobby(host, "Host", new LobbySettings("Game"));
        var lobbyId = created.Lobby!.LobbyId;
        service.JoinLobby(lobbyId, member, "Member", LobbyRole.Player);
        Assert.False(service.TransferHost(lobbyId, member, host).Success);
        Assert.True(service.TransferHost(lobbyId, host, member).Success);
        Assert.False(service.TransferHost(lobbyId, host, member).Success);

        var newHost = member;
        Assert.True(service.SetReady(lobbyId, newHost, true).Success);
        Assert.False(service.UpdateSettings(lobbyId, host, new LobbySettings("Changed")).Success);
        Assert.True(service.UpdateSettings(lobbyId, newHost, new LobbySettings("Changed")).Success);
        Assert.All(service.GetLobby(lobbyId)!.Players, p => Assert.False(p.IsReady));

        Assert.False(service.KickMember(lobbyId, host, newHost).Success);
        Assert.True(service.KickMember(lobbyId, newHost, host).Success);
        Assert.False(service.JoinLobby(lobbyId, host, "Host", LobbyRole.Player).Success);
    }

    [Fact]
    public void Chat_EnforcesChannelsSanitizationRateLimitsHistoryAndVisibility()
    {
        var now = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        var service = new LobbyService(utcClock: () => now, chatHistoryLimit: 10, maxChatLength: 20, maxMessagesPerMinute: 2);
        var host = Guid.NewGuid();
        var spectator = Guid.NewGuid();
        var lobbyOnly = Guid.NewGuid();
        var lobbyId = service.CreateLobby(host, "Host").Lobby!.LobbyId;
        service.JoinLobby(lobbyId, spectator, "Spec", LobbyRole.Spectator);
        service.JoinLobby(lobbyId, lobbyOnly, "LobbyOnly", LobbyRole.LobbyOnly);

        Assert.False(service.SendChat(lobbyId, host, LobbyChatChannel.Observer, "no").Success);
        Assert.False(service.SendChat(lobbyId, spectator, LobbyChatChannel.Party, "no").Success);
        Assert.False(service.SendChat(lobbyId, Guid.NewGuid(), LobbyChatChannel.Lobby, "no").Success);
        Assert.False(service.SendChat(lobbyId, host, LobbyChatChannel.Lobby, "   ").Success);
        Assert.False(service.SendChat(lobbyId, host, LobbyChatChannel.Lobby, new string('x', 21)).Success);

        var sent = service.SendChat(lobbyId, host, LobbyChatChannel.Party, "  hello\u0007 world\n ");
        Assert.True(sent.Success);
        Assert.Equal("hello world", sent.Message!.Text);
        Assert.Equal(LobbyRole.Player, sent.Message.SenderRole);
        Assert.Equal(now, sent.Message.TimestampUtc);
        Assert.True(service.SendChat(lobbyId, host, LobbyChatChannel.Lobby, "second").Success);
        var limited = service.SendChat(lobbyId, host, LobbyChatChannel.Lobby, "third");
        Assert.False(limited.Success);
        Assert.Contains("rate limit", limited.Error, StringComparison.OrdinalIgnoreCase);

        Assert.True(service.SendChat(lobbyId, spectator, LobbyChatChannel.Observer, "watch").Success);
        Assert.True(service.SendChat(lobbyId, lobbyOnly, LobbyChatChannel.Observer, "chat").Success);
        Assert.True(service.SendChat(lobbyId, spectator, LobbyChatChannel.Lobby, "lobby").Success);

        var hostHistory = service.GetChatHistory(lobbyId, host);
        Assert.DoesNotContain(hostHistory, m => m.Channel == LobbyChatChannel.Observer);
        Assert.Equal(3, hostHistory.Count);
        Assert.Contains(hostHistory, m => m.Text == "hello world" && m.Channel == LobbyChatChannel.Party);
        var specHistory = service.GetChatHistory(lobbyId, spectator);
        Assert.DoesNotContain(specHistory, m => m.Channel == LobbyChatChannel.Party);
        Assert.Contains(specHistory, m => m.Channel == LobbyChatChannel.Observer);
        Assert.False(service.SendChat(Guid.NewGuid(), host, LobbyChatChannel.Lobby, "invalid").Success);
    }

    [Fact]
    public void PublicLobbyListing_ExcludesPrivateAndClosedLobbies()
    {
        var service = new LobbyService();
        var publicLobby = service.CreateLobby(Guid.NewGuid(), "A", new LobbySettings("Alpha"));
        service.CreateLobby(Guid.NewGuid(), "B", new LobbySettings("Beta", LobbyVisibility.Private));
        var hostC = Guid.NewGuid();
        var closed = service.CreateLobby(hostC, "C", new LobbySettings("Gamma"));
        service.LeaveLobby(closed.Lobby!.LobbyId, hostC);

        var listed = Assert.Single(service.ListPublicLobbies());
        Assert.Equal(publicLobby.Lobby!.LobbyId, listed.LobbyId);
        Assert.Equal("Alpha", listed.Name);
    }
}

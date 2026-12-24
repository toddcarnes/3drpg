namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class LobbyRulesTests
{
    private static LobbyState CreateLobby(LobbySettings? settings = null, Guid? hostId = null)
        => LobbyRules.CreateLobby(Guid.NewGuid(), "ABC123", hostId ?? Guid.NewGuid(), "Host", settings);

    [Fact]
    public void CreateLobby_ValidatesSettingsAndMakesHostFirstPlayer()
    {
        Assert.Contains(LobbyRules.ValidateSettings(new LobbySettings("")), e => e.Contains("name", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(LobbyRules.ValidateSettings(new LobbySettings("X", MaxPlayers: 7)), e => e.Contains("MaxPlayers", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(LobbyRules.ValidateSettings(new LobbySettings("X", MaxSpectators: -1)), e => e.Contains("MaxSpectators", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            LobbyRules.ValidateSettings(new LobbySettings("X", WorldCreation: new WorldCreationSettings(WorldSize: (WorldSize)99))),
            e => e.Contains("WorldSize", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            LobbyRules.ValidateSettings(new LobbySettings("X", WorldCreation: new WorldCreationSettings(WorldName: new string('a', 81)))),
            e => e.Contains("World name", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            LobbyRules.ValidateSettings(new LobbySettings("X", WorldCreation: new WorldCreationSettings(ModPackIds: new[] { " " }))),
            e => e.Contains("Mod pack ids", StringComparison.OrdinalIgnoreCase));
        Assert.Throws<ArgumentException>(() => LobbyRules.CreateLobby(Guid.NewGuid(), "code", Guid.NewGuid(), "Host", new LobbySettings("")));

        var hostId = Guid.NewGuid();
        var lobby = LobbyRules.CreateLobby(Guid.NewGuid(), "JOIN1", hostId, "Host", new LobbySettings("My Game"));
        Assert.Equal(LobbyStatus.PreGame, lobby.Status);
        var host = Assert.Single(lobby.Members);
        Assert.Equal(hostId, host.PlayerId);
        Assert.True(host.IsHost);
        Assert.Equal(LobbyRole.Player, host.Role);
        Assert.False(host.IsReady);
        Assert.Equal(0, host.JoinOrder);
    }

    [Fact]
    public void JoinLobby_ValidatesVisibilityPasswordBansRolesAndCapacity()
    {
        var hostId = Guid.NewGuid();
        var lobby = CreateLobby(new LobbySettings("Private", LobbyVisibility.Private, MaxPlayers: 2, MaxSpectators: 1, Password: "secret"), hostId);
        var player2 = Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(() => LobbyRules.JoinLobby(lobby, player2, "P2", LobbyRole.Player));
        Assert.Throws<InvalidOperationException>(() => LobbyRules.JoinLobby(lobby, player2, "P2", LobbyRole.Player, password: "bad"));
        lobby = LobbyRules.JoinLobby(lobby, player2, "P2", LobbyRole.Player, password: "secret");
        var player3 = Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(() => LobbyRules.JoinLobby(lobby, player3, "P3", LobbyRole.Player, password: "secret"));
        lobby = LobbyRules.JoinLobby(lobby, player3, "S1", LobbyRole.Spectator, password: "secret");
        Assert.Throws<InvalidOperationException>(() => LobbyRules.JoinLobby(lobby, Guid.NewGuid(), "S2", LobbyRole.Spectator, password: "secret"));
        lobby = LobbyRules.JoinLobby(lobby, Guid.NewGuid(), "Lobby", LobbyRole.LobbyOnly, password: "secret");
        Assert.Equal(2, lobby.Players.Count);
        Assert.Single(lobby.Spectators);
        Assert.Single(lobby.LobbyOnlyMembers);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.JoinLobby(lobby, player2, "Again", LobbyRole.Player, password: "secret"));

        var inviteLobby = CreateLobby(new LobbySettings("Friends", LobbyVisibility.FriendsOrInvite));
        Assert.Throws<InvalidOperationException>(() => LobbyRules.JoinLobby(inviteLobby, Guid.NewGuid(), "F", LobbyRole.Player));
        inviteLobby = LobbyRules.JoinLobby(inviteLobby, Guid.NewGuid(), "Friend", LobbyRole.Player, isInvited: true);
        Assert.Equal(2, inviteLobby.Members.Count);

        var kicked = LobbyRules.KickMember(lobby, hostId, player2);
        Assert.Contains(kicked.Banned, id => id == player2);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.JoinLobby(kicked, player2, "P2", LobbyRole.Player, password: "secret"));
    }

    [Fact]
    public void ReadinessRolesSettingsAndHostTransfer_EnforceAuthorityAndResetReady()
    {
        var hostId = Guid.NewGuid();
        var lobby = CreateLobby(new LobbySettings("Game", MaxPlayers: 2), hostId);
        var second = Guid.NewGuid();
        lobby = LobbyRules.JoinLobby(lobby, second, "Second", LobbyRole.Player);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.SetReady(lobby, Guid.NewGuid(), true));
        var spectator = Guid.NewGuid();
        lobby = LobbyRules.JoinLobby(lobby, spectator, "Spec", LobbyRole.Spectator);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.SetReady(lobby, spectator, true));
        lobby = LobbyRules.SetReady(lobby, hostId, true);
        lobby = LobbyRules.SetReady(lobby, second, true);
        Assert.All(lobby.Players, p => Assert.True(p.IsReady));

        var changedSettings = lobby.Settings with { MilestoneLeveling = true };
        Assert.Throws<InvalidOperationException>(() => LobbyRules.UpdateSettings(lobby, second, changedSettings));
        lobby = LobbyRules.UpdateSettings(lobby, hostId, changedSettings);
        Assert.All(lobby.Players, p => Assert.False(p.IsReady));
        Assert.Throws<ArgumentException>(() => LobbyRules.UpdateSettings(lobby, hostId, lobby.Settings with { MaxPlayers = 0 }));

        Assert.Throws<InvalidOperationException>(() => LobbyRules.TransferHost(lobby, second, hostId));
        Assert.Throws<InvalidOperationException>(() => LobbyRules.TransferHost(lobby, hostId, spectator));
        var transferred = LobbyRules.TransferHost(lobby, hostId, second);
        Assert.True(transferred.Members.Single(m => m.PlayerId == second).IsHost);
        Assert.False(transferred.Members.Single(m => m.PlayerId == hostId).IsHost);

        Assert.Throws<InvalidOperationException>(() => LobbyRules.SetRole(lobby, hostId, hostId, LobbyRole.Spectator));
        Assert.Throws<InvalidOperationException>(() => LobbyRules.SetRole(lobby, second, hostId, LobbyRole.Spectator));
        var roleChanged = LobbyRules.SetRole(lobby, second, second, LobbyRole.Spectator);
        Assert.Equal(LobbyRole.Spectator, roleChanged.Members.Single(m => m.PlayerId == second).Role);
        var switchedBack = LobbyRules.SetRole(roleChanged, second, second, LobbyRole.Player);
        Assert.Equal(LobbyRole.Player, switchedBack.Members.Single(m => m.PlayerId == second).Role);
        Assert.False(switchedBack.Members.Single(m => m.PlayerId == second).IsReady);
    }

    [Fact]
    public void LeaveHostMigration_OccursPreGameAndAutoClosesWhenEmptyOrPlayerless()
    {
        var hostId = Guid.NewGuid();
        var lobby = CreateLobby(hostId: hostId);
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();
        lobby = LobbyRules.JoinLobby(lobby, second, "Second", LobbyRole.Player);
        lobby = LobbyRules.JoinLobby(lobby, third, "Third", LobbyRole.Player);
        var spectator = Guid.NewGuid();
        lobby = LobbyRules.JoinLobby(lobby, spectator, "Spec", LobbyRole.Spectator);

        var afterHostLeaves = LobbyRules.LeaveLobby(lobby, hostId);
        Assert.True(afterHostLeaves.Members.Single(m => m.PlayerId == second).IsHost);
        Assert.Equal(LobbyStatus.PreGame, afterHostLeaves.Status);

        var offline = LobbyRules.MarkMemberOffline(afterHostLeaves, second);
        Assert.False(offline.Members.Single(m => m.PlayerId == second).IsOnline);
        var online = LobbyRules.ReconnectMember(offline, second);
        Assert.True(online.Members.Single(m => m.PlayerId == second).IsOnline);

        var noPlayers = LobbyRules.LeaveLobby(LobbyRules.LeaveLobby(online, second), third);
        Assert.Equal(LobbyStatus.Closed, noPlayers.Status);

        var empty = LobbyRules.LeaveLobby(CreateLobby(hostId: hostId), hostId);
        Assert.Equal(LobbyStatus.Closed, empty.Status);
    }

    [Fact]
    public void StagingStartSpectatorFollowAndInGameRoleSwitching_AreValidated()
    {
        var hostId = Guid.NewGuid();
        var lobby = CreateLobby(hostId: hostId);
        var second = Guid.NewGuid();
        lobby = LobbyRules.JoinLobby(lobby, second, "Second", LobbyRole.Player);
        var spectator = Guid.NewGuid();
        lobby = LobbyRules.JoinLobby(lobby, spectator, "Spec", LobbyRole.Spectator);
        var lobbyOnly = Guid.NewGuid();
        lobby = LobbyRules.JoinLobby(lobby, lobbyOnly, "LobbyOnly", LobbyRole.LobbyOnly);

        var char1 = Guid.NewGuid();
        var char2 = Guid.NewGuid();

        lobby = LobbyRules.AssignCharacter(lobby, hostId, hostId, char1);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.StartLobby(lobby, hostId));
        Assert.Throws<InvalidOperationException>(() => LobbyRules.AssignCharacter(lobby, second, second, char1));
        Assert.Equal(char1, lobby.Members.Single(m => m.PlayerId == hostId).StagedCharacterId);
        lobby = LobbyRules.AssignCharacter(lobby, second, second, char2);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.StartLobby(lobby, hostId));
        lobby = LobbyRules.SetReady(lobby, hostId, true);
        lobby = LobbyRules.SetReady(lobby, second, true);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.StartLobby(lobby, hostId, new[] { char1, Guid.NewGuid() }));
        Assert.Throws<InvalidOperationException>(() => LobbyRules.StartLobby(lobby, second));
        var started = LobbyRules.StartLobby(lobby, hostId, new[] { char1, char2 });
        Assert.Equal(LobbyStatus.InGame, started.Status);
        Assert.Equal(LobbyRole.Spectator, started.Members.Single(m => m.PlayerId == spectator).Role);

        Assert.Throws<InvalidOperationException>(() => LobbyRules.JoinLobby(started, Guid.NewGuid(), "LatePlayer", LobbyRole.Player));
        var lateSpec = LobbyRules.JoinLobby(started, Guid.NewGuid(), "LateSpec", LobbyRole.Spectator);
        Assert.Equal(LobbyStatus.InGame, lateSpec.Status);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.SetReady(started, hostId, false));
        Assert.Throws<InvalidOperationException>(() => LobbyRules.AssignCharacter(started, hostId, hostId, Guid.NewGuid()));
        Assert.Throws<InvalidOperationException>(() => LobbyRules.SetRole(started, second, second, LobbyRole.Spectator));
        var switchedSpec = LobbyRules.SetRole(started, lobbyOnly, lobbyOnly, LobbyRole.Spectator);
        Assert.Equal(LobbyRole.Spectator, switchedSpec.Members.Single(m => m.PlayerId == lobbyOnly).Role);

        Assert.Throws<InvalidOperationException>(() => LobbyRules.SetFollowTarget(started, spectator, spectator, Guid.NewGuid(), new[] { char1, char2 }));
        var followed = LobbyRules.SetFollowTarget(started, spectator, spectator, char2, new[] { char1, char2 });
        Assert.Equal(char2, followed.Members.Single(m => m.PlayerId == spectator).FollowCharacterId);
        var overview = LobbyRules.SetFollowTarget(followed, hostId, spectator, null, new[] { char1, char2 });
        Assert.Null(overview.Members.Single(m => m.PlayerId == spectator).FollowCharacterId);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.SetFollowTarget(started, hostId, hostId, char1, new[] { char1, char2 }));

        Assert.Throws<InvalidOperationException>(() => LobbyRules.KickMember(lobby, hostId, hostId));
        var kicked = LobbyRules.KickMember(lobby, hostId, second);
        Assert.DoesNotContain(kicked.Members, m => m.PlayerId == second);
        Assert.Equal(LobbyStatus.Closed, LobbyRules.CloseLobby(kicked).Status);
        Assert.Throws<InvalidOperationException>(() => LobbyRules.JoinLobby(LobbyRules.CloseLobby(kicked), Guid.NewGuid(), "X", LobbyRole.Spectator));
    }

    [Fact]
    public void TransferHost_IsRejectedInResumeLobbyToKeepOwnerAsHost()
    {
        var hostId = Guid.NewGuid();
        var guestId = Guid.NewGuid();
        var lobby = LobbyRules.CreateLobby(
            Guid.NewGuid(),
            "RESUME",
            hostId,
            "Owner",
            new LobbySettings("Resume Lobby", ResumeSaveId: "save-slot-1"));
        lobby = LobbyRules.JoinLobby(lobby, guestId, "Guest", LobbyRole.Player);

        var error = Assert.Throws<InvalidOperationException>(() => LobbyRules.TransferHost(lobby, hostId, guestId));
        Assert.Contains("Resume Lobby", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(lobby.Members.Single(m => m.PlayerId == hostId).IsHost);
        Assert.False(lobby.Members.Single(m => m.PlayerId == guestId).IsHost);
    }

    [FsCheck.Xunit.Property(MaxTest = 50)]
    public bool JoinOrder_IsStrictlyIncreasingAcrossSuccessiveJoins(int rawCount)
    {
        var count = (int)(Math.Abs((long)rawCount) % 5);
        var lobby = CreateLobby();
        for (var i = 0; i < count; i++)
        {
            lobby = LobbyRules.JoinLobby(lobby, Guid.NewGuid(), $"P{i}", i % 2 == 0 ? LobbyRole.Spectator : LobbyRole.LobbyOnly);
        }

        var orders = lobby.Members.Select(m => m.JoinOrder).ToArray();
        return orders.SequenceEqual(orders.OrderBy(o => o)) && orders.Distinct().Count() == orders.Length;
    }
}

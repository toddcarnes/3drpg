namespace Engine.Server.Tests;

using Xunit;

public sealed class SocialServiceTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly SocialService social;

    public SocialServiceTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-social-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
        this.social = new SocialService(Path.Combine(this.tempDirectory, "profiles.db"));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(this.tempDirectory))
            {
                Directory.Delete(this.tempDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task Profiles_CreateSanitizeAuthenticateRotateAndSearch()
    {
        Assert.False((await this.social.CreateProfileAsync("")).Success);
        Assert.False((await this.social.CreateProfileAsync(new string('x', 40))).Success);
        Assert.False((await this.social.CreateProfileAsync("bad\u0007name")).Success);

        var created = await this.social.CreateProfileAsync("  Aria  ", avatar: "portrait-1", color: "#ff0000");
        Assert.True(created.Success, created.Error);
        Assert.Equal("Aria", created.Profile!.DisplayName);
        Assert.Contains("#", created.Profile.FriendTag);
        Assert.False(string.IsNullOrWhiteSpace(created.AuthToken));

        var authenticated = await this.social.AuthenticateAsync(created.Profile.PlayerId, created.AuthToken!);
        Assert.True(authenticated.Success, authenticated.Error);
        Assert.Equal(created.Profile.FriendTag, authenticated.Profile!.FriendTag);
        Assert.False((await this.social.AuthenticateAsync(created.Profile.PlayerId, "wrong")).Success);
        Assert.False((await this.social.AuthenticateAsync(Guid.NewGuid(), created.AuthToken!)).Success);

        var rotated = await this.social.RotateTokenAsync(created.Profile.PlayerId);
        Assert.True(rotated.Success);
        Assert.False((await this.social.AuthenticateAsync(created.Profile.PlayerId, created.AuthToken!)).Success);
        Assert.True((await this.social.AuthenticateAsync(created.Profile.PlayerId, rotated.AuthToken!)).Success);

        var second = await this.social.CreateProfileAsync("Borin");
        Assert.NotEqual(created.Profile.FriendTag, second.Profile!.FriendTag);
        var foundByName = await this.social.FindProfilesAsync("ari");
        Assert.Contains(foundByName, p => p.PlayerId == created.Profile.PlayerId);
        var foundByTag = await this.social.FindProfilesAsync(created.Profile.FriendTag);
        Assert.Equal(created.Profile.PlayerId, Assert.Single(foundByTag).PlayerId);
        Assert.Equal(created.Profile.PlayerId, (await this.social.GetProfileAsync(created.Profile.PlayerId))!.PlayerId);
        Assert.Null(await this.social.GetProfileAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task FriendRequests_AcceptDeclineAutoAcceptRemoveAndCaps()
    {
        var a = (await this.social.CreateProfileAsync("Aria")).Profile!;
        var b = (await this.social.CreateProfileAsync("Borin")).Profile!;
        var c = (await this.social.CreateProfileAsync("Cora")).Profile!;

        Assert.False((await this.social.SendFriendRequestAsync(a.PlayerId, a.PlayerId)).Success);
        Assert.True((await this.social.SendFriendRequestAsync(a.PlayerId, b.PlayerId)).Success);
        Assert.False((await this.social.SendFriendRequestAsync(a.PlayerId, b.PlayerId)).Success);
        Assert.Single(await this.social.ListFriendRequestsAsync(a.PlayerId));
        Assert.Single(await this.social.ListFriendRequestsAsync(b.PlayerId));

        var accepted = await this.social.RespondToFriendRequestAsync(b.PlayerId, a.PlayerId, accept: true);
        Assert.True(accepted.Success, accepted.Error);
        Assert.Empty(await this.social.ListFriendRequestsAsync(a.PlayerId));
        Assert.Contains(await this.social.ListFriendsAsync(a.PlayerId), p => p.PlayerId == b.PlayerId);
        Assert.Contains(await this.social.ListFriendsAsync(b.PlayerId), p => p.PlayerId == a.PlayerId);
        Assert.False((await this.social.SendFriendRequestAsync(a.PlayerId, b.PlayerId)).Success);
        Assert.True((await this.social.SendFriendRequestAsync(a.PlayerId, c.PlayerId)).Success);
        Assert.False((await this.social.SendFriendRequestAsync(a.PlayerId, c.PlayerId)).Success);
        Assert.True((await this.social.RespondToFriendRequestAsync(c.PlayerId, a.PlayerId, accept: false)).Success);
        Assert.DoesNotContain(await this.social.ListFriendsAsync(a.PlayerId), p => p.PlayerId == c.PlayerId);

        Assert.True((await this.social.SendFriendRequestAsync(c.PlayerId, a.PlayerId)).Success);
        var autoAccept = await this.social.SendFriendRequestAsync(a.PlayerId, c.PlayerId);
        Assert.True(autoAccept.Success, autoAccept.Error);
        Assert.Contains(await this.social.ListFriendsAsync(a.PlayerId), p => p.PlayerId == c.PlayerId);

        Assert.True(await this.social.RemoveFriendAsync(a.PlayerId, c.PlayerId));
        Assert.DoesNotContain(await this.social.ListFriendsAsync(c.PlayerId), p => p.PlayerId == a.PlayerId);
        Assert.False(await this.social.RemoveFriendAsync(a.PlayerId, c.PlayerId));

        var cappedSocial = new SocialService(Path.Combine(this.tempDirectory, "cap.db"), maxPendingRequests: 1);
        var ca = (await cappedSocial.CreateProfileAsync("CA")).Profile!;
        var cb = (await cappedSocial.CreateProfileAsync("CB")).Profile!;
        var cc = (await cappedSocial.CreateProfileAsync("CC")).Profile!;
        Assert.True((await cappedSocial.SendFriendRequestAsync(ca.PlayerId, cb.PlayerId)).Success);
        Assert.Equal("request_cap", (await cappedSocial.SendFriendRequestAsync(ca.PlayerId, cc.PlayerId)).ErrorCode);
    }

    [Fact]
    public async Task Blocking_RemovesFriendshipAndRequestsAndBlocksFutureRequests()
    {
        var a = (await this.social.CreateProfileAsync("Aria")).Profile!;
        var b = (await this.social.CreateProfileAsync("Borin")).Profile!;
        await this.social.SendFriendRequestAsync(a.PlayerId, b.PlayerId);
        await this.social.RespondToFriendRequestAsync(b.PlayerId, a.PlayerId, accept: true);
        Assert.True((await this.social.BlockPlayerAsync(a.PlayerId, b.PlayerId)).Success);
        Assert.Empty(await this.social.ListFriendsAsync(a.PlayerId));
        Assert.Empty(await this.social.ListFriendsAsync(b.PlayerId));
        Assert.Equal("blocked", (await this.social.SendFriendRequestAsync(b.PlayerId, a.PlayerId)).ErrorCode);
        Assert.Equal("blocked", (await this.social.SendFriendRequestAsync(a.PlayerId, b.PlayerId)).ErrorCode);
        Assert.False((await this.social.BlockPlayerAsync(a.PlayerId, a.PlayerId)).Success);
        Assert.True(await this.social.UnblockPlayerAsync(a.PlayerId, b.PlayerId));
        Assert.True((await this.social.SendFriendRequestAsync(b.PlayerId, a.PlayerId)).Success);
    }

    [Fact]
    public async Task Presence_IsVisibleOnlyToFriendsAndRespectsAppearOffline()
    {
        var a = (await this.social.CreateProfileAsync("Aria")).Profile!;
        var b = (await this.social.CreateProfileAsync("Borin")).Profile!;
        var stranger = (await this.social.CreateProfileAsync("Stranger")).Profile!;
        await this.social.SendFriendRequestAsync(a.PlayerId, b.PlayerId);
        await this.social.RespondToFriendRequestAsync(b.PlayerId, a.PlayerId, accept: true);

        this.social.SetPresence(a.PlayerId, PlayerPresence.InGame);
        this.social.SetPresence(b.PlayerId, PlayerPresence.InLobby);
        var bView = await this.social.GetFriendPresencesAsync(b.PlayerId);
        Assert.Equal(PlayerPresence.InGame, Assert.Single(bView).Status);
        Assert.Empty(await this.social.GetFriendPresencesAsync(stranger.PlayerId));

        this.social.SetPresence(a.PlayerId, PlayerPresence.AppearOffline);
        var hidden = await this.social.GetFriendPresencesAsync(b.PlayerId);
        Assert.Equal(PlayerPresence.Offline, Assert.Single(hidden).Status);
        this.social.ClearPresence(a.PlayerId);
        Assert.Equal(PlayerPresence.Offline, Assert.Single(await this.social.GetFriendPresencesAsync(b.PlayerId)).Status);
    }
}

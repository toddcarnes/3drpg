namespace Engine.Server.Tests;

using Engine.Core.Content;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class FailureRecoveryServerTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public FailureRecoveryServerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-failure-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        this.runtime = new GameServerRuntime(
            new JsonContentLoader(Path.Combine(directory!.FullName, "Content")),
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"),
            rng: RngState.Create(123));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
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
    public async Task SearchProfiles_FindsByDisplayOrFriendTagAndExcludesSelf()
    {
        var aria = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "Aria",
            Password = "secret",
        }));
        var borin = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "Borin",
            Password = "secret",
        }));

        var byName = Assert.IsType<ProfileSearchResponse>(await this.runtime.HandleAsync(new SearchProfilesRequest
        {
            PlayerId = aria.PlayerId,
            Query = "bor",
        }));
        var found = Assert.Single(byName.Results);
        Assert.Equal(borin.PlayerId, found.PlayerId);
        Assert.Equal("Borin", found.DisplayName);
        Assert.Equal(borin.FriendTag, found.FriendTag);

        var byTag = Assert.IsType<ProfileSearchResponse>(await this.runtime.HandleAsync(new SearchProfilesRequest
        {
            PlayerId = aria.PlayerId,
            Query = borin.FriendTag,
        }));
        Assert.Contains(byTag.Results, result => result.PlayerId == borin.PlayerId);

        var selfOnly = Assert.IsType<ProfileSearchResponse>(await this.runtime.HandleAsync(new SearchProfilesRequest
        {
            PlayerId = aria.PlayerId,
            Query = "Aria",
        }));
        Assert.DoesNotContain(selfOnly.Results, result => result.PlayerId == aria.PlayerId);
        Assert.Empty(selfOnly.Results);

        var emptyQuery = Assert.IsType<ProfileSearchResponse>(await this.runtime.HandleAsync(new SearchProfilesRequest
        {
            PlayerId = aria.PlayerId,
            Query = "   ",
        }));
        Assert.Empty(emptyQuery.Results);
    }
}

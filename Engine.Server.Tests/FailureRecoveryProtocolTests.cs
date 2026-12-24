namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class FailureRecoveryProtocolTests
{
    private static T RoundTrip<T>(T message)
    {
        var bytes = MessagePackSerializer.Serialize(message);
        var result = MessagePackSerializer.Deserialize<T>(bytes);
        Assert.NotNull(result);
        var bytesAgain = MessagePackSerializer.Serialize(result);
        Assert.Equal(bytes, bytesAgain);
        return result;
    }

    [Fact]
    public void ProfileSearchAndWeaponMasteryOptions_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var search = RoundTrip(new SearchProfilesRequest { PlayerId = playerId, Query = "Aria" });
        Assert.Equal(playerId, search.PlayerId);
        Assert.Equal("Aria", search.Query);

        var results = RoundTrip(new ProfileSearchResponse
        {
            PlayerId = playerId,
            Results = new[]
            {
                new ProfileSearchResultMessage { PlayerId = targetId, DisplayName = "Aria", FriendTag = "Aria#1234" },
            },
        });
        Assert.Equal(playerId, results.PlayerId);
        var result = Assert.Single(results.Results);
        Assert.Equal(targetId, result.PlayerId);
        Assert.Equal("Aria#1234", result.FriendTag);

        var detail = RoundTrip(new GameCharacterDetailResponse
        {
            CharacterId = Guid.NewGuid(),
            WeaponMasteryReplaceOptions = new[]
            {
                new GameWeaponMasteryOptionMessage { ItemId = "flail", Name = "Flail", MasteryProperty = "Sap" },
            },
            WeaponMasteryLearnOptions = new[]
            {
                new GameWeaponMasteryOptionMessage { ItemId = "longsword", Name = "Longsword", MasteryProperty = "Sap" },
            },
        });
        Assert.Equal("flail", Assert.Single(detail.WeaponMasteryReplaceOptions).ItemId);
        Assert.Equal("Sap", Assert.Single(detail.WeaponMasteryLearnOptions).MasteryProperty);
    }
}

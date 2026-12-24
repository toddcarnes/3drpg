namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class SessionAuthorityProtocolTests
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
    public void SharedTimeVotingAndLeaveMessages_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var actionId = Guid.NewGuid();
        var other = Guid.NewGuid();

        var vote = RoundTrip(new VoteSharedTimeActionRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            ActionId = actionId,
            Approve = true,
        });
        Assert.Equal(playerId, vote.PlayerId);
        Assert.Equal(gameId, vote.GameId);
        Assert.Equal(actionId, vote.ActionId);
        Assert.True(vote.Approve);

        var cancel = RoundTrip(new CancelSharedTimeActionRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            ActionId = actionId,
        });
        Assert.Equal(actionId, cancel.ActionId);

        var leave = RoundTrip(new LeaveGameRequest { PlayerId = playerId, GameId = gameId });
        Assert.Equal(playerId, leave.PlayerId);
        Assert.Equal(gameId, leave.GameId);

        var leaveResponse = RoundTrip(new LeaveGameResponse
        {
            GameId = gameId,
            Success = true,
            Message = "Left.",
            SessionEnded = true,
        });
        Assert.True(leaveResponse.SessionEnded);
        Assert.Equal("Left.", leaveResponse.Message);

        var snapshot = RoundTrip(new GameSnapshotResponse
        {
            GameId = gameId,
            PendingSharedTimeAction = new GamePendingSharedTimeActionMessage
            {
                ActionId = actionId,
                Kind = "long_rest",
                Description = "Mira proposes a Long Rest (8h).",
                InitiatorPlayerId = playerId,
                InitiatorCharacterId = Guid.NewGuid(),
                InitiatorName = "Mira",
                Voters = new[]
                {
                    new GamePendingSharedTimeVoterMessage { PlayerId = playerId, DisplayName = "Host", Status = 1 },
                    new GamePendingSharedTimeVoterMessage { PlayerId = other, DisplayName = "Guest", Status = 0 },
                },
                EligibleCount = 2,
                YesVotes = 1,
                ExpiresAtUtcTicks = 123456789L,
            },
        });
        Assert.NotNull(snapshot.PendingSharedTimeAction);
        Assert.Equal("long_rest", snapshot.PendingSharedTimeAction!.Kind);
        Assert.Equal(2, snapshot.PendingSharedTimeAction.Voters.Length);
        Assert.Equal(2, snapshot.PendingSharedTimeAction.EligibleCount);
        Assert.Equal(1, snapshot.PendingSharedTimeAction.YesVotes);
        Assert.Equal(123456789L, snapshot.PendingSharedTimeAction.ExpiresAtUtcTicks);
    }
}

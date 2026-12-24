namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class SaveProtocolTests
{
    private static T RoundTrip<T>(T message)
    {
        var bytes = MessagePackSerializer.Serialize(message);
        var result = MessagePackSerializer.Deserialize<T>(bytes);
        Assert.NotNull(result);
        Assert.Equal(bytes, MessagePackSerializer.Serialize(result));
        return result;
    }

    [Fact]
    public void SaveRequests_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var save = RoundTrip(new SaveGameRequest { PlayerId = playerId, SaveId = "slot-1", DisplayName = "My Campaign" });
        Assert.Equal(playerId, save.PlayerId);
        Assert.Equal("slot-1", save.SaveId);
        Assert.Equal("My Campaign", save.DisplayName);

        var load = RoundTrip(new LoadGameRequest { PlayerId = playerId, SaveId = "slot-1" });
        Assert.Equal("slot-1", load.SaveId);
        Assert.Equal(playerId, RoundTrip(new ListSavesRequest { PlayerId = playerId }).PlayerId);
        var delete = RoundTrip(new DeleteSaveRequest { PlayerId = playerId, SaveId = "slot-2" });
        Assert.Equal("slot-2", delete.SaveId);
    }

    [Fact]
    public void SaveListAndEvents_RoundTrip()
    {
        var gameId = Guid.NewGuid();
        var list = RoundTrip(new SaveListResponse
        {
            Saves = new[]
            {
                new SaveSlotMessage
                {
                    SaveId = "slot-1",
                    DisplayName = "Campaign",
                    CreatedAtTicks = 100,
                    UpdatedAtTicks = 200,
                    ElapsedSeconds = 500,
                    GameId = gameId,
                    SceneId = "collapsed-watchtower",
                    PartySummary = "Aria",
                    ContentFingerprint = "fp",
                    SchemaVersion = 1,
                    Corrupt = false,
                    Recovered = true,
                    NeedsMigration = false,
                },
            },
        });
        var slot = Assert.Single(list.Saves);
        Assert.Equal(gameId, slot.GameId);
        Assert.True(slot.Recovered);

        var completed = RoundTrip(new SaveCompletedEvent { SaveId = "slot-1", DisplayName = "Campaign", ElapsedSeconds = 500, UpdatedAtTicks = 200, AutoSave = true });
        Assert.True(completed.AutoSave);
        var failed = RoundTrip(new SaveFailedEvent { Code = "missing_content", Message = "Missing item" });
        Assert.Equal("missing_content", failed.Code);
        var restored = RoundTrip(new GameRestoredEvent
        {
            GameId = gameId,
            SaveId = "slot-1",
            ElapsedSeconds = 500,
            SceneId = "collapsed-watchtower",
            CharacterCount = 2,
            Recovered = true,
            Warnings = new[] { "Recovered backup" },
        });
        Assert.Equal(2, restored.CharacterCount);
        Assert.Equal("Recovered backup", restored.Warnings[0]);
        var autoStarted = RoundTrip(new AutoSaveStartedEvent { SaveId = "slot-1" });
        Assert.Equal("slot-1", autoStarted.SaveId);
        var auto = RoundTrip(new AutoSaveCompletedEvent { SaveId = "slot-1", UpdatedAtTicks = 300 });
        Assert.Equal("slot-1", auto.SaveId);
    }
}

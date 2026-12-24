namespace Engine.Integration.Tests;

using Engine.Protocol;
using UI.TUI;
using Xunit;

public sealed class SaveStatusTests
{
    [Fact]
    public void SaveStatusTracker_TransitionsAndFormatsHeaderMarkup()
    {
        var tracker = new SaveStatusTracker();
        Assert.Equal(SaveStatusKind.None, tracker.Kind);
        Assert.Null(tracker.BuildMarkup());

        tracker.Apply(new AutoSaveStartedEvent { SaveId = "slot-1" });
        Assert.Equal(SaveStatusKind.Saving, tracker.Kind);
        Assert.Contains("Saving", tracker.BuildMarkup());

        var updatedTicks = new DateTime(2026, 12, 24, 15, 30, 45, DateTimeKind.Utc).Ticks;
        tracker.Apply(new AutoSaveCompletedEvent { SaveId = "slot-1", UpdatedAtTicks = updatedTicks });
        Assert.Equal(SaveStatusKind.Saved, tracker.Kind);
        var localTime = new DateTime(updatedTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss");
        Assert.Contains($"Saved {localTime}", tracker.BuildMarkup());

        tracker.Apply(new SaveFailedEvent { Code = "io", Message = "disk full" });
        Assert.Equal(SaveStatusKind.Failed, tracker.Kind);
        Assert.Equal("io", tracker.ErrorCode);
        Assert.Equal("disk full", tracker.ErrorMessage);
        Assert.Contains("Save failed", tracker.BuildMarkup());
        Assert.Contains("progress not saved", tracker.BuildMarkup());

        tracker.Reset();
        Assert.Equal(SaveStatusKind.None, tracker.Kind);
        Assert.Null(tracker.BuildMarkup());
        Assert.Null(tracker.ErrorCode);
    }

    [Fact]
    public void SaveAndLeaveRequest_TargetsActiveGameSlotWithoutOverridingIt()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var request = TuiApplication.BuildSaveAndLeaveRequest(playerId, gameId);
        Assert.Equal(playerId, request.PlayerId);
        Assert.Equal(gameId, request.GameId);
        Assert.Equal(string.Empty, request.SaveId);
        Assert.Equal(string.Empty, request.DisplayName);
    }
}

namespace Engine.Integration.Tests;

using UI.TUI;
using Xunit;

/// <summary>Regression tests for the Leave Without Saving confirmation flow (#175).</summary>
public sealed class LeaveWithoutSavingTests
{
    [Fact]
    public void HostLeaveChoices_IncludeSaveLeaveWithoutSavingAndCancel()
    {
        Assert.Equal(
            new[] { "Save & Leave", "Leave Without Saving", "Cancel" },
            TuiLeaveFlow.HostLeaveChoices);
    }

    [Fact]
    public void LeaveWithoutSavingConfirmation_DefaultsToCancel_AndWarnsAboutDiscardedProgress()
    {
        Assert.Equal("Cancel", TuiLeaveFlow.LeaveWithoutSavingChoices[0]);
        Assert.Contains("Yes, Leave Without Saving", TuiLeaveFlow.LeaveWithoutSavingChoices);

        var warning = string.Join('\n', TuiLeaveFlow.BuildLeaveWithoutSavingWarningLines());
        Assert.Contains("Are you sure", warning, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("all players", warning, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("last autosave or manual save", warning, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("discarded", warning, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildLeaveRequest_SetsSkipSaveOnlyWhenRequested()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();

        var withoutSaving = TuiLeaveFlow.BuildLeaveRequest(playerId, gameId, skipSave: true);
        Assert.Equal(playerId, withoutSaving.PlayerId);
        Assert.Equal(gameId, withoutSaving.GameId);
        Assert.True(withoutSaving.SkipSave);

        var normal = TuiLeaveFlow.BuildLeaveRequest(playerId, gameId, skipSave: false);
        Assert.False(normal.SkipSave);
    }
}

namespace Engine.Server.Tests;

using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class GameSessionTests : IDisposable
{
    private readonly string tempDirectory;

    public GameSessionTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-session-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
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

    private static GameState CreateState(long clockSeconds = 10)
    {
        var character = new Character
        {
            Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            OwnerId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Name = "Aria",
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = AbilityScores.StandardArray,
            Progression = ProgressionInputs.LevelOne("fighter") with { HitPointGains = new[] { 10 } },
            CurrentHp = 11,
            MaxHp = 11,
        };
        var member = new PartyMember(character.Id, character.OwnerId);
        return new GameState(
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [character.Id] = character },
            new GameClock(clockSeconds),
            new RngState(42, 0));
    }

    [Fact]
    public async Task AutosaveCoordinator_CoalescesDirtySnapshotsAndFlushesLatest()
    {
        var fake = new FakeSaveManager();
        await using var coordinator = new AutosaveCoordinator(fake);
        var state1 = CreateState(10);
        var state2 = CreateState(20);
        coordinator.NotifyDirty(state1, Metadata("slot", "Campaign"));
        coordinator.NotifyDirty(state2, Metadata("slot", "Campaign"));
        Assert.True(coordinator.HasPending);
        Assert.Equal(1, coordinator.CoalescedCount);

        var flushed = await coordinator.FlushAsync();
        Assert.True(flushed);
        Assert.False(coordinator.HasPending);
        Assert.Single(fake.SavedStates);
        Assert.Equal(20, fake.SavedStates[0].Clock.ElapsedSeconds);
        Assert.Equal(1, coordinator.SaveCount);

        var triggered = await coordinator.TriggerAsync(state1 with { Clock = new GameClock(30) }, Metadata("slot-2", "Campaign"));
        Assert.True(triggered.Success);
        Assert.Equal(2, fake.SavedStates.Count);
        Assert.Equal(30, fake.SavedStates[1].Clock.ElapsedSeconds);
        Assert.False(await coordinator.FlushAsync());
    }

    [Fact]
    public async Task AutosaveCoordinator_PeriodicLoopAndDisposeFlushPending()
    {
        var fake = new FakeSaveManager();
        var coordinator = new AutosaveCoordinator(fake, TimeSpan.FromMilliseconds(20));
        coordinator.NotifyDirty(CreateState(77), Metadata("slot", "Campaign"));
        for (var i = 0; i < 100 && fake.SavedStates.Count == 0; i++)
        {
            await Task.Delay(10);
        }

        Assert.Single(fake.SavedStates);
        Assert.Equal(77, fake.SavedStates[0].Clock.ElapsedSeconds);
        await coordinator.DisposeAsync();

        var fake2 = new FakeSaveManager();
        var disposeCoordinator = new AutosaveCoordinator(fake2);
        disposeCoordinator.NotifyDirty(CreateState(88), Metadata("slot", "Campaign"));
        await disposeCoordinator.DisposeAsync();
        Assert.Single(fake2.SavedStates);
    }

    [Fact]
    public async Task AutosaveCoordinator_RetainsPendingSnapshotOnFailureAndRetries()
    {
        var fake = new FakeSaveManager { FailNextSave = true };
        await using var coordinator = new AutosaveCoordinator(fake);
        var results = new List<SaveOperationResult>();
        coordinator.AutosaveFinished += (result, _) => results.Add(result);
        coordinator.NotifyDirty(CreateState(55), Metadata("slot", "Campaign"));

        var first = await coordinator.FlushWithResultAsync();
        Assert.False(first.Success);
        Assert.True(coordinator.HasPending);
        Assert.Single(results);
        Assert.False(results[0].Success);

        var second = await coordinator.FlushWithResultAsync();
        Assert.True(second.Success, second.Error);
        Assert.False(coordinator.HasPending);
        Assert.Equal(2, results.Count);
        Assert.Equal(1, coordinator.SaveCount);
        Assert.Single(fake.SavedStates);
        Assert.Equal(55, fake.SavedStates[0].Clock.ElapsedSeconds);
    }

    [Fact]
    public async Task AutosaveCoordinator_TriggerAutoSaveEmitsStartedAndCompletedEvents()
    {
        var fake = new FakeSaveManager();
        await using var coordinator = new AutosaveCoordinator(fake);
        var started = 0;
        var completed = 0;
        SaveMetadata? startedMetadata = null;
        coordinator.AutosaveStarted += metadata =>
        {
            started++;
            startedMetadata = metadata;
        };
        coordinator.AutosaveFinished += (result, _) =>
        {
            Assert.True(result.Success);
            completed++;
        };

        var result = await coordinator.TriggerAsync(CreateState(66), Metadata("slot", "Campaign"), autoSave: true);
        Assert.True(result.Success, result.Error);
        Assert.Equal(1, started);
        Assert.Equal(1, completed);
        Assert.Equal("slot", startedMetadata?.SaveId);
        Assert.Single(fake.SavedStates);
    }

    [Fact]
    public async Task GameSession_RequestAutosaveQueuesImmediateFlushAndRaisesProtocolEvents()
    {
        var fake = new FakeSaveManager();
        var initial = CreateState(10);
        await using var session = new GameSession(
            Guid.NewGuid(),
            initial,
            fake,
            "active-slot",
            "Active Campaign",
            autosaveInterval: TimeSpan.FromHours(1));
        var started = new TaskCompletionSource<AutoSaveStartedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        var completed = new TaskCompletionSource<AutoSaveCompletedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.AutoSaveStarted += evt => started.TrySetResult(evt);
        session.AutoSaveCompleted += evt => completed.TrySetResult(evt);

        session.SetState(initial with { Clock = new GameClock(42) });
        session.RequestAutosave();

        var startedEvent = await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var completedEvent = await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("active-slot", startedEvent.SaveId);
        Assert.Equal("active-slot", completedEvent.SaveId);
        Assert.True(completedEvent.UpdatedAtTicks > 0);
        Assert.Single(fake.SavedStates);
        Assert.Equal(42, fake.SavedStates[0].Clock.ElapsedSeconds);
    }

    [Fact]
    public async Task GameSession_PeriodicAutosaveIntervalIsWiredFromConstructor()
    {
        var fake = new FakeSaveManager();
        var initial = CreateState(10);
        await using var session = new GameSession(
            Guid.NewGuid(),
            initial,
            fake,
            "active-slot",
            "Active Campaign",
            autosaveInterval: TimeSpan.FromMilliseconds(20));
        session.SetState(initial with { Clock = new GameClock(77) });

        for (var i = 0; i < 100 && fake.SavedStates.Count == 0; i++)
        {
            await Task.Delay(10);
        }

        Assert.Single(fake.SavedStates);
        Assert.Equal(77, fake.SavedStates[0].Clock.ElapsedSeconds);
    }

    [Fact]
    public async Task GameSession_AutosaveFailureRaisesFailedEventAndKeepsStatePending()
    {
        var fake = new FakeSaveManager { FailNextSave = true };
        var initial = CreateState(10);
        await using var session = new GameSession(
            Guid.NewGuid(),
            initial,
            fake,
            "active-slot",
            "Active Campaign",
            autosaveInterval: TimeSpan.FromHours(1));
        var failed = new TaskCompletionSource<SaveFailedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.AutoSaveFailed += evt => failed.TrySetResult(evt);

        var result = await session.TriggerAutosaveAsync();

        Assert.False(result.Success);
        var failedEvent = await failed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("io", failedEvent.Code);
        Assert.Equal("disk full", failedEvent.Message);
        Assert.True(session.Autosave.HasPending);

        var retry = await session.FlushAutosaveAsync();
        Assert.True(retry.Success, retry.Error);
        Assert.False(session.Autosave.HasPending);
    }

    [Fact]
    public async Task GameSession_ManualSaveLoadSaveAsAndShutdownWorkWithSqliteManager()
    {
        var manager = new SaveManager(this.tempDirectory);
        var initial = CreateState(10);
        var session = new GameSession(Guid.NewGuid(), initial, manager, "active-slot", "Active Campaign");
        var stateChangedCount = 0;
        session.StateChanged += _ => stateChangedCount++;

        session.SetState(initial with { Clock = new GameClock(120) });
        Assert.Equal(1, stateChangedCount);
        var flush = await session.FlushAutosaveAsync();
        Assert.True(flush.Success, flush.Error);
        Assert.Equal(1, session.Autosave.SaveCount);

        session.SetState(initial with { Clock = new GameClock(300) });
        var saveAs = await session.SaveAsync("branch-slot", "Branch Campaign");
        Assert.True(saveAs.Success, saveAs.Error);
        Assert.Equal("branch-slot", saveAs.Metadata!.SaveId);
        // Save As writes a snapshot copy without retargeting the active autosave slot (#142).
        Assert.Equal("active-slot", session.SaveId);
        Assert.Equal("Active Campaign", session.DisplayName);

        var loaded = await session.LoadAsync("active-slot");
        Assert.True(loaded.Success, loaded.Error);
        Assert.Equal(120, session.State.Clock.ElapsedSeconds);
        Assert.Equal("active-slot", session.SaveId);
        Assert.Equal(120, loaded.State!.Clock.ElapsedSeconds);

        var list = await manager.ListSavesAsync();
        Assert.Equal(2, list.Count);
        Assert.Contains(list, s => s.SaveId == "active-slot" && s.DisplayName == "Active Campaign");
        Assert.Contains(list, s => s.SaveId == "branch-slot" && s.DisplayName == "Branch Campaign");

        await session.ShutdownAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.LoadAsync("active-slot"));
    }

    [Fact]
    public async Task GameSession_DefeatSuppressesSavingAndPreservesCombatCheckpoint()
    {
        var fake = new FakeSaveManager();
        var initial = CreateState(10);
        var characterId = initial.Party.Active[0].CharacterId;
        var session = new GameSession(Guid.NewGuid(), initial, fake, "active-slot", "Active Campaign", autosaveInterval: TimeSpan.FromHours(1));
        session.SetState(
            initial with { Characters = new Dictionary<Guid, Character> { [characterId] = initial.Characters[characterId] with { CurrentHp = 4 } } },
            markDirty: false);

        // Entering combat saves the living pre-combat state as the checkpoint.
        session.SetState(session.State with { ActiveCombat = new CombatState(Guid.NewGuid()) });
        var checkpoint = Assert.Single(fake.SavedStates);
        Assert.Equal(4, checkpoint.Characters[characterId].CurrentHp);
        Assert.Null(checkpoint.ActiveCombat);

        // Party defeat is never autosaved, manually saved, triggered, flushed, or written on shutdown.
        session.SetState(
            session.State with
            {
                ActiveCombat = null,
                Characters = new Dictionary<Guid, Character>
                {
                    [characterId] = session.State.Characters[characterId] with { CurrentHp = 0, IsDead = true },
                },
            });
        Assert.Single(fake.SavedStates);
        Assert.False(session.Autosave.HasPending);
        session.RequestAutosave();
        Assert.False(session.Autosave.HasPending);
        var manual = await session.SaveAsync("branch-slot", "Branch");
        Assert.False(manual.Success);
        Assert.Equal(SaveErrorCode.Unavailable, manual.Code);
        var triggered = await session.TriggerAutosaveAsync();
        Assert.False(triggered.Success);
        Assert.Equal(SaveErrorCode.Unavailable, triggered.Code);
        var flushed = await session.FlushAutosaveAsync();
        Assert.True(flushed.Success);
        Assert.Single(fake.SavedStates);
        await session.ShutdownAsync();
        Assert.Single(fake.SavedStates);
        Assert.Equal(4, fake.SavedStates[0].Characters[characterId].CurrentHp);
    }

    private static SaveMetadata Metadata(string saveId, string displayName)
        => new(saveId, displayName, DateTime.UtcNow, DateTime.UtcNow, 0, Guid.Empty, null, "Aria", "fp", SaveCodec.CurrentSchemaVersion);

    private sealed class FakeSaveManager : ISaveManager
    {
        public List<GameState> SavedStates { get; } = new();

        public bool FailNextSave { get; set; }

        public Task SaveAsync(GameState state, CancellationToken cancellationToken = default)
        {
            this.SavedStates.Add(state);
            return Task.CompletedTask;
        }

        public Task<SaveOperationResult> SaveSlotAsync(GameState state, SaveMetadata metadata, CancellationToken cancellationToken = default)
        {
            if (this.FailNextSave)
            {
                this.FailNextSave = false;
                return Task.FromResult(new SaveOperationResult(false, metadata, SaveErrorCode.Io, "disk full"));
            }

            this.SavedStates.Add(state);
            return Task.FromResult(new SaveOperationResult(true, metadata));
        }
    }
}

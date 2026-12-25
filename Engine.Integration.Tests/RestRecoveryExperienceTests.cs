namespace Engine.Integration.Tests;

using Engine.Protocol;
using UI.TUI;
using Xunit;

public sealed class RestRecoveryExperienceTests
{
    [Fact]
    public void ShortRestPreview_ComputesRangesCapsAndDescriptions()
    {
        var member = new GamePartyMemberSnapshotMessage
        {
            CharacterId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            Name = "Aria",
            CurrentHp = 4,
            MaxHp = 20,
            HitDiceRemaining = 2,
            HitDiceTotal = 3,
        };
        var detail = new GameCharacterDetailResponse
        {
            CharacterId = member.CharacterId,
            Name = member.Name,
            HitDie = 10,
            AbilityScores = new Dictionary<string, int> { ["Constitution"] = 14 },
        };

        var preview = RestRecoveryExperience.ComputeShortRestPreview(member, detail, 2);
        Assert.Equal(2, preview.Dice);
        Assert.Equal(10, preview.DieSize);
        Assert.Equal(2, preview.ConstitutionModifier);
        Assert.Equal(3, preview.PerDieMin);
        Assert.Equal(12, preview.PerDieMax);
        Assert.Equal(6, preview.TotalMin);
        Assert.Equal(24, preview.TotalMax);
        Assert.Equal(10, preview.ProjectedMinHp);
        Assert.Equal(20, preview.ProjectedMaxHp);
        Assert.Equal(2, preview.RemainingBefore);
        Assert.Equal(0, preview.RemainingAfter);

        var description = RestRecoveryExperience.BuildShortRestOptionDescription(member, detail, 2);
        Assert.Contains("2d10 +2", description);
        Assert.Contains("heals 6-24 HP", description);
        Assert.Contains("HP 4/20 -> 10-20/20", description);
        Assert.Contains("Hit Dice 2->0", description);
        Assert.Contains("capped", description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Spend no Hit Dice", RestRecoveryExperience.BuildShortRestOptionDescription(member, detail, 0));

        var weakDetail = new GameCharacterDetailResponse
        {
            CharacterId = member.CharacterId,
            Name = member.Name,
            HitDie = 6,
            AbilityScores = new Dictionary<string, int> { ["Constitution"] = 6 },
        };
        var weakPreview = RestRecoveryExperience.ComputeShortRestPreview(member, weakDetail, 1);
        Assert.Equal(-2, weakPreview.ConstitutionModifier);
        Assert.Equal(1, weakPreview.PerDieMin);
        Assert.Equal(4, weakPreview.PerDieMax);
    }

    [Fact]
    public void RestAvailability_ShowsDisabledReasonsCooldownAndStableWait()
    {
        var healthy = new GamePartyMemberSnapshotMessage
        {
            CharacterId = Guid.NewGuid(),
            Name = "Healthy",
            CurrentHp = 10,
            MaxHp = 20,
            HitDiceRemaining = 1,
            HitDiceTotal = 1,
        };
        var stable = new GamePartyMemberSnapshotMessage
        {
            CharacterId = healthy.CharacterId,
            Name = healthy.Name,
            CurrentHp = 0,
            MaxHp = healthy.MaxHp,
            IsStable = true,
            HitDiceRemaining = 0,
            HitDiceTotal = healthy.HitDiceTotal,
        };
        var snapshot = new GameSnapshotResponse
        {
            ElapsedSeconds = 8 * 3600,
            ActiveParty = new[] { healthy },
            Rest = new GameRestStatusMessage
            {
                LastLongRestCompletedSeconds = 8 * 3600,
                NextLongRestAvailableSeconds = 24 * 3600,
                LongRestCooldownSeconds = 16 * 3600,
            },
        };

        var cooldown = RestRecoveryExperience.GetRestAvailability(snapshot, healthy);
        Assert.True(cooldown.CanShortRest);
        Assert.False(cooldown.CanLongRest);
        Assert.Contains("must wait 16h more", cooldown.LongRestReason);
        Assert.False(cooldown.CanWaitForConsciousness);
        Assert.Equal("not at 0 HP", cooldown.WaitReason);

        var stableAvailability = RestRecoveryExperience.GetRestAvailability(
            new GameSnapshotResponse { ElapsedSeconds = snapshot.ElapsedSeconds, ActiveParty = new[] { stable } },
            stable);
        Assert.False(stableAvailability.CanShortRest);
        Assert.Equal("unconscious at 0 HP", stableAvailability.ShortRestReason);
        Assert.False(stableAvailability.CanLongRest);
        Assert.True(stableAvailability.CanWaitForConsciousness);
        Assert.Null(stableAvailability.WaitReason);

        var combatAvailability = RestRecoveryExperience.GetRestAvailability(
            new GameSnapshotResponse { InCombat = true, ActiveParty = new[] { stable } },
            stable);
        Assert.False(combatAvailability.CanShortRest);
        Assert.Equal("in combat", combatAvailability.ShortRestReason);
        Assert.False(combatAvailability.CanLongRest);
        Assert.Equal("in combat", combatAvailability.LongRestReason);
        Assert.False(combatAvailability.CanWaitForConsciousness);

        var member = new GamePartyMemberSnapshotMessage
        {
            CharacterId = healthy.CharacterId,
            OwnerId = healthy.OwnerId,
            Name = "Aria",
            CurrentHp = 4,
            MaxHp = 20,
            HitDiceRemaining = 2,
            HitDiceTotal = 3,
            Exhaustion = 1,
        };
        var detail = new GameCharacterDetailResponse
        {
            CharacterId = member.CharacterId,
            Name = member.Name,
            HitDie = 10,
            AbilityScores = new Dictionary<string, int> { ["Constitution"] = 14 },
        };
        var dead = new GamePartyMemberSnapshotMessage
        {
            CharacterId = Guid.NewGuid(),
            Name = "Fallen",
            CurrentHp = 0,
            MaxHp = 10,
            IsDead = true,
        };
        var partySnapshot = new GameSnapshotResponse
        {
            ElapsedSeconds = 0,
            ActiveParty = new[] { member, stable, dead },
        };

        var shortLines = RestRecoveryExperience.BuildShortRestConfirmationLines(
            partySnapshot,
            new[] { new ShortRestSelection(member, detail, 2) },
            coopVote: true);
        var shortText = string.Join('\n', shortLines);
        Assert.Contains("Short Rest (1 hour)", shortText);
        Assert.Contains("Clock: 00:00:00 -> 01:00:00 (+1h)", shortText);
        Assert.Contains("Aria: 2 Hit Dice", shortText);
        Assert.Contains("Hit Dice 2->0", shortText);
        Assert.Contains("recharge Short-Rest feature resources and spell slots", shortText);
        Assert.Contains("rolled by the server", shortText);
        Assert.Contains("Co-op: this opens a party vote", shortText);
        Assert.Contains("Interruption rules", shortText);

        var longLines = RestRecoveryExperience.BuildLongRestConfirmationLines(
            partySnapshot,
            new[] { "Aria: prepared spells changed", "Aria: Weapon Mastery Flail (Sap) -> Longsword (Sap)" },
            coopVote: true);
        var longText = string.Join('\n', longLines);
        Assert.Contains("Long Rest (8 hours)", longText);
        Assert.Contains("+8h", longText);
        Assert.Contains("at least 16 hours must pass", longText);
        Assert.Contains("Aria: prepared spells changed", longText);
        Assert.Contains("HP 4/20 -> 20/20", longText);
        Assert.Contains("Hit Dice 2/3 -> 3/3", longText);
        Assert.Contains("Exhaustion 1 -> 0", longText);
        Assert.Contains("Stable 0 HP -> regains consciousness with 1 HP after 1d4 hours", longText);
        Assert.Contains("Fallen: Dead (unchanged)", longText);
        Assert.Contains("Co-op: this opens a party vote", longText);

        var waitText = string.Join('\n', RestRecoveryExperience.BuildWaitRecoveryConfirmationLines(partySnapshot, stable));
        Assert.Contains("Wait to Regain Consciousness", waitText);
        Assert.Contains("1d4 hours", waitText);
        Assert.Contains("HP 0/20 -> 1/20", waitText);
    }

    [Fact]
    public void LifeStatusAndDefeatSummary_ExposeStableDyingDeadAndCheckpointSafety()
    {
        var dying = new GamePartyMemberSnapshotMessage
        {
            CharacterId = Guid.NewGuid(),
            Name = "Dying",
            CurrentHp = 0,
            MaxHp = 12,
            IsStable = false,
            DeathSaveSuccesses = 1,
            DeathSaveFailures = 2,
        };
        Assert.Equal("Dying 1/2", RestRecoveryExperience.FormatPartyMemberLifeStatus(dying, inCombat: true));
        Assert.Equal("Unconscious 0 HP", RestRecoveryExperience.FormatPartyMemberLifeStatus(dying, inCombat: false));
        Assert.Equal("Stable 0 HP", RestRecoveryExperience.FormatLifeStatus(isDead: false, hp: 0, isStable: true, deathSaveSuccesses: 1, deathSaveFailures: 2, inCombat: false));
        Assert.Equal("Dead", RestRecoveryExperience.FormatPartyMemberLifeStatus(new GamePartyMemberSnapshotMessage { CurrentHp = 0, IsDead = true }, inCombat: false));
        Assert.Equal("Dying 1/2", RestRecoveryExperience.FormatPartyMemberLifeStatus(dying, inCombat: true));
        Assert.Equal(string.Empty, RestRecoveryExperience.FormatPartyMemberLifeStatus(new GamePartyMemberSnapshotMessage { CurrentHp = 5, MaxHp = 12 }, inCombat: false));
        Assert.Equal("Dead", RestRecoveryExperience.FormatLifeStatus(isDead: true, hp: 0, isStable: false, deathSaveSuccesses: 0, deathSaveFailures: 0, inCombat: false));

        var dead = new GamePartyMemberSnapshotMessage
        {
            CharacterId = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            Name = "Fallen",
            CurrentHp = 0,
            MaxHp = 10,
            IsDead = true,
        };
        var snapshot = new GameSnapshotResponse
        {
            SceneName = "Collapsed Watchtower",
            ElapsedSeconds = 3661,
            ActiveParty = new[] { dead },
            PartyDefeated = true,
            PartyAllIncapacitated = true,
        };
        var checkpoint = new SaveSlotMessage
        {
            SaveId = "slot-1",
            DisplayName = "Watchtower Checkpoint",
            LastSaveWasAutosave = true,
            UpdatedAtTicks = DateTime.UtcNow.Ticks,
            ElapsedSeconds = 1800,
        };
        var hostLines = string.Join('\n', RestRecoveryExperience.BuildDefeatSummaryLines(snapshot, checkpoint, isHost: true, isCoop: true));
        Assert.Contains("All active party members have died.", hostLines);
        Assert.Contains("Scene: Collapsed Watchtower | Clock 01:01:01", hostLines);
        Assert.Contains("Fallen: HP 0/10 | Dead", hostLines);
        Assert.Contains("Latest checkpoint: Watchtower Checkpoint [Autosave]", hostLines);
        Assert.Contains("Defeat was NOT saved", hostLines);
        Assert.Contains("Resume Lobby", hostLines);

        var guestLines = string.Join('\n', RestRecoveryExperience.BuildDefeatSummaryLines(snapshot, null, isHost: false, isCoop: true));
        Assert.Contains("Latest checkpoint: managed by host", guestLines);
        Assert.Contains("Waiting for the host", guestLines);
        Assert.DoesNotContain("Resume Lobby", guestLines);

        var soloLines = string.Join('\n', RestRecoveryExperience.BuildDefeatSummaryLines(snapshot, checkpoint, isHost: true, isCoop: false));
        Assert.Contains("Retry from Last Save reloads the latest checkpoint.", soloLines);
        Assert.True(RestRecoveryExperience.SameSpellSet(new[] { "alarm", "shield" }, new[] { "SHIELD", "alarm" }));
    }

    [Fact]
    public void PendingSharedTimePanel_ShowsPersonalRestChoiceSummaries()
    {
        var hostId = Guid.NewGuid();
        var guestId = Guid.NewGuid();
        var pending = new GamePendingSharedTimeActionMessage
        {
            ActionId = Guid.NewGuid(),
            Kind = "short_rest",
            Description = "HostWizard proposes a Short Rest (1h) (HostWizard: 1 Hit Die).",
            InitiatorPlayerId = hostId,
            InitiatorName = "HostWizard",
            EligibleCount = 2,
            YesVotes = 1,
            ExpiresAtUtcTicks = DateTime.UtcNow.AddSeconds(30).Ticks,
            Voters = new[]
            {
                new GamePendingSharedTimeVoterMessage
                {
                    PlayerId = hostId,
                    DisplayName = "Host",
                    Status = 1,
                    HitDiceToSpend = 1,
                    ChoiceSummary = "HostWizard: 1 Hit Die",
                },
                new GamePendingSharedTimeVoterMessage
                {
                    PlayerId = guestId,
                    DisplayName = "Guest",
                    Status = 0,
                },
            },
        };

        var panel = TuiApplication.FormatPendingSharedTimeAction(pending, guestId, DateTime.UtcNow, includeControls: true);
        Assert.Contains("Host: approved - HostWizard: 1 Hit Die", panel);
        Assert.Contains("Guest: waiting", panel);
        Assert.Contains("[Y] Approve", panel);
        Assert.Contains("Short Rest (1h)", panel);
    }
}

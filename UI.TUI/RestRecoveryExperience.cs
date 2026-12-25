namespace UI.TUI;

using System.Globalization;
using Engine.Protocol;

/// <summary>Availability and human-readable blocked reasons for rest/recovery actions.</summary>
/// <param name="CanShortRest">Whether a Short Rest can be started now.</param>
/// <param name="ShortRestReason">Blocked reason for Short Rest.</param>
/// <param name="CanLongRest">Whether a Long Rest can be started now.</param>
/// <param name="LongRestReason">Blocked reason for Long Rest.</param>
/// <param name="CanWaitForConsciousness">Whether the controlled Stable 0-HP character can wait 1d4 hours.</param>
/// <param name="WaitReason">Blocked reason for waiting to regain consciousness.</param>
internal sealed record RestAvailability(
    bool CanShortRest,
    string? ShortRestReason,
    bool CanLongRest,
    string? LongRestReason,
    bool CanWaitForConsciousness,
    string? WaitReason);

/// <summary>Server-side-agreeing preview of spending Hit Dice during a Short Rest.</summary>
/// <param name="Dice">Number of Hit Dice selected.</param>
/// <param name="DieSize">Hit die size (for example 10 for d10).</param>
/// <param name="ConstitutionModifier">Constitution modifier added to each die.</param>
/// <param name="PerDieMin">Minimum healing per die (1 + CON modifier, minimum 1).</param>
/// <param name="PerDieMax">Maximum healing per die (die size + CON modifier, minimum 1).</param>
/// <param name="TotalMin">Minimum total healing before HP cap.</param>
/// <param name="TotalMax">Maximum total healing before HP cap.</param>
/// <param name="CurrentHp">HP before the rest.</param>
/// <param name="MaxHp">Maximum HP.</param>
/// <param name="ProjectedMinHp">HP after minimum roll, capped at MaxHp.</param>
/// <param name="ProjectedMaxHp">HP after maximum roll, capped at MaxHp.</param>
/// <param name="RemainingBefore">Hit Dice remaining before the rest.</param>
/// <param name="RemainingAfter">Hit Dice remaining after the rest.</param>
internal sealed record ShortRestDicePreview(
    int Dice,
    int DieSize,
    int ConstitutionModifier,
    int PerDieMin,
    int PerDieMax,
    int TotalMin,
    int TotalMax,
    int CurrentHp,
    int MaxHp,
    int ProjectedMinHp,
    int ProjectedMaxHp,
    int RemainingBefore,
    int RemainingAfter);

/// <summary>One character's selected Hit Dice for Short Rest preview/confirmation.</summary>
/// <param name="Member">Party snapshot member.</param>
/// <param name="Detail">Character detail used for die size and Constitution.</param>
/// <param name="Dice">Selected Hit Dice count.</param>
internal sealed record ShortRestSelection(
    GamePartyMemberSnapshotMessage Member,
    GameCharacterDetailResponse Detail,
    int Dice);

/// <summary>Pure formatting and preview helpers for rest, downed/stable status, and defeat recovery.</summary>
internal static class RestRecoveryExperience
{
    /// <summary>Returns the party member controlled by the viewer, falling back to the first active member.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="playerId">Viewer player id.</param>
    /// <returns>Controlled party member or null.</returns>
    public static GamePartyMemberSnapshotMessage? GetControlledMember(GameSnapshotResponse snapshot, Guid? playerId)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.ActiveParty.FirstOrDefault(member => playerId is { } id && member.OwnerId == id)
            ?? snapshot.ActiveParty.FirstOrDefault();
    }

    /// <summary>Formats an explicit life/downed status tag, or empty when conscious and alive.</summary>
    /// <param name="isDead">Whether dead.</param>
    /// <param name="hp">Current hit points.</param>
    /// <param name="isStable">Whether stable at 0 HP.</param>
    /// <param name="deathSaveSuccesses">Death save successes.</param>
    /// <param name="deathSaveFailures">Death save failures.</param>
    /// <param name="inCombat">Whether combat is active.</param>
    /// <returns>Status tag or empty string.</returns>
    public static string FormatLifeStatus(
        bool isDead,
        int hp,
        bool isStable,
        int deathSaveSuccesses,
        int deathSaveFailures,
        bool inCombat)
    {
        if (isDead)
        {
            return "Dead";
        }

        if (hp > 0)
        {
            return string.Empty;
        }

        if (isStable)
        {
            return "Stable 0 HP";
        }

        return inCombat
            ? $"Dying {deathSaveSuccesses}/{deathSaveFailures}"
            : "Unconscious 0 HP";
    }

    /// <summary>Formats a party member's explicit life status.</summary>
    /// <param name="member">Party snapshot member.</param>
    /// <param name="inCombat">Whether combat is active.</param>
    /// <returns>Status tag or empty string.</returns>
    public static string FormatPartyMemberLifeStatus(GamePartyMemberSnapshotMessage member, bool inCombat)
    {
        ArgumentNullException.ThrowIfNull(member);
        return FormatLifeStatus(member.IsDead, member.CurrentHp, member.IsStable, member.DeathSaveSuccesses, member.DeathSaveFailures, inCombat);
    }

    /// <summary>Formats a combatant's explicit life status.</summary>
    /// <param name="combatant">Combatant snapshot.</param>
    /// <returns>Status tag or empty string.</returns>
    public static string FormatCombatantLifeStatus(GameCombatantSnapshotMessage combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return FormatLifeStatus(combatant.IsDead, combatant.Hp, combatant.IsStable, combatant.DeathSaveSuccesses, combatant.DeathSaveFailures, inCombat: true);
    }

    /// <summary>Computes rest and stable-wait availability and blocked reasons.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="controlled">Controlled party member, if any.</param>
    /// <returns>Availability result.</returns>
    public static RestAvailability GetRestAvailability(GameSnapshotResponse snapshot, GamePartyMemberSnapshotMessage? controlled)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        string? sharedBlocked = null;
        if (snapshot.InCombat)
        {
            sharedBlocked = "in combat";
        }
        else if (controlled is null)
        {
            sharedBlocked = "no active character";
        }
        else if (controlled.IsDead)
        {
            sharedBlocked = "dead";
        }
        else if (controlled.CurrentHp <= 0)
        {
            sharedBlocked = "unconscious at 0 HP";
        }
        else if (!string.IsNullOrWhiteSpace(snapshot.Rest?.ActiveRestKind))
        {
            sharedBlocked = "a rest is already active";
        }

        var shortReason = sharedBlocked;
        var longReason = sharedBlocked;
        if (longReason is null && snapshot.Rest?.NextLongRestAvailableSeconds is { } nextAvailable)
        {
            var remaining = nextAvailable - snapshot.ElapsedSeconds;
            if (remaining > 0)
            {
                longReason = $"must wait {FormatDuration(remaining)} more between Long Rests";
            }
        }

        string? waitReason = null;
        var canWait = false;
        if (snapshot.InCombat)
        {
            waitReason = "in combat";
        }
        else if (controlled is null)
        {
            waitReason = "no active character";
        }
        else if (controlled.IsDead)
        {
            waitReason = "dead";
        }
        else if (controlled.CurrentHp > 0)
        {
            waitReason = "not at 0 HP";
        }
        else if (!controlled.IsStable)
        {
            waitReason = "not stable";
        }
        else
        {
            canWait = true;
        }

        return new RestAvailability(
            shortReason is null,
            shortReason,
            longReason is null,
            longReason,
            canWait,
            waitReason);
    }

    /// <summary>Computes the Short Rest Hit Die preview matching server rules.</summary>
    /// <param name="member">Party member snapshot.</param>
    /// <param name="detail">Character detail.</param>
    /// <param name="dice">Selected dice count.</param>
    /// <returns>Computed preview.</returns>
    public static ShortRestDicePreview ComputeShortRestPreview(
        GamePartyMemberSnapshotMessage member,
        GameCharacterDetailResponse detail,
        int dice)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(detail);
        var clampedDice = Math.Clamp(dice, 0, Math.Max(0, member.HitDiceRemaining));
        var conScore = detail.AbilityScores.TryGetValue("Constitution", out var score) ? score : 10;
        var conModifier = (int)Math.Floor((conScore - 10) / 2.0);
        var dieSize = Math.Max(1, detail.HitDie);
        var perDieMin = Math.Max(1, 1 + conModifier);
        var perDieMax = Math.Max(1, dieSize + conModifier);
        var totalMin = clampedDice * perDieMin;
        var totalMax = clampedDice * perDieMax;
        return new ShortRestDicePreview(
            clampedDice,
            dieSize,
            conModifier,
            perDieMin,
            perDieMax,
            totalMin,
            totalMax,
            member.CurrentHp,
            member.MaxHp,
            Math.Min(member.MaxHp, member.CurrentHp + totalMin),
            Math.Min(member.MaxHp, member.CurrentHp + totalMax),
            member.HitDiceRemaining,
            Math.Max(0, member.HitDiceRemaining - clampedDice));
    }

    /// <summary>Builds the option description shown in the Short Rest dice picker.</summary>
    /// <param name="member">Party member snapshot.</param>
    /// <param name="detail">Character detail.</param>
    /// <param name="dice">Selected dice count.</param>
    /// <returns>Plain-text description.</returns>
    public static string BuildShortRestOptionDescription(
        GamePartyMemberSnapshotMessage member,
        GameCharacterDetailResponse detail,
        int dice)
    {
        var preview = ComputeShortRestPreview(member, detail, dice);
        var modifier = preview.ConstitutionModifier >= 0
            ? $"+{preview.ConstitutionModifier.ToString(CultureInfo.InvariantCulture)}"
            : preview.ConstitutionModifier.ToString(CultureInfo.InvariantCulture);
        if (preview.Dice == 0)
        {
            return $"Spend no Hit Dice. {FormatHp(member.CurrentHp, member.MaxHp)}; Hit Dice {member.HitDiceRemaining}/{Math.Max(member.HitDiceTotal, member.HitDiceRemaining)}.";
        }

        var description =
            $"{preview.Dice}d{preview.DieSize} {modifier} per die (min 1): heals {preview.TotalMin}-{preview.TotalMax} HP; " +
            $"HP {FormatHp(member.CurrentHp, member.MaxHp)} -> {preview.ProjectedMinHp}-{preview.ProjectedMaxHp}/{member.MaxHp}; " +
            $"Hit Dice {preview.RemainingBefore}->{preview.RemainingAfter}.";
        if (member.CurrentHp >= member.MaxHp)
        {
            description += " Already at maximum HP; spent dice heal nothing.";
        }
        else if (preview.ProjectedMaxHp >= member.MaxHp)
        {
            description += " Healing may be capped at maximum HP.";
        }

        return description;
    }

    /// <summary>Builds Short Rest confirmation lines for the selected characters.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="selections">Selected Hit Dice per character.</param>
    /// <param name="coopVote">Whether the rest opens a co-op party vote.</param>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildShortRestConfirmationLines(
        GameSnapshotResponse snapshot,
        IReadOnlyList<ShortRestSelection> selections,
        bool coopVote)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(selections);
        var lines = new List<string>
        {
            "Short Rest (1 hour)",
            $"Clock: {FormatClock(snapshot.ElapsedSeconds)} -> {FormatClock(snapshot.ElapsedSeconds + 3600)} (+1h)",
        };
        if (selections.Count == 0)
        {
            lines.Add("No living controlled characters are available to spend Hit Dice.");
        }
        else
        {
            foreach (var selection in selections)
            {
                var preview = ComputeShortRestPreview(selection.Member, selection.Detail, selection.Dice);
                lines.Add(
                    $"{selection.Member.Name}: {(preview.Dice == 0 ? "no Hit Dice" : $"{preview.Dice} Hit {(preview.Dice == 1 ? "Die" : "Dice")}")}; " +
                    $"HP {FormatHp(selection.Member.CurrentHp, selection.Member.MaxHp)} -> {preview.ProjectedMinHp}-{preview.ProjectedMaxHp}/{selection.Member.MaxHp}; " +
                    $"Hit Dice {preview.RemainingBefore}->{preview.RemainingAfter}.");
            }
        }

        lines.Add("All living active party members recharge Short-Rest feature resources and spell slots.");
        lines.Add("Hit Dice are rolled by the server when you confirm; per-die results appear in the shared log.");
        if (coopVote)
        {
            lines.Add("Co-op: this opens a party vote. Other players choose their own Hit Dice when approving.");
        }

        lines.AddRange(BuildRestInterruptionRulesLines());
        return lines;
    }

    /// <summary>Builds party-wide before/after effect lines for a Long Rest.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildLongRestPartyEffectLines(GameSnapshotResponse snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var lines = new List<string>();
        foreach (var member in snapshot.ActiveParty)
        {
            if (member.IsDead)
            {
                lines.Add($"{member.Name}: Dead (unchanged)");
            }
            else if (member.CurrentHp <= 0)
            {
                lines.Add($"{member.Name}: Stable 0 HP -> regains consciousness with 1 HP after 1d4 hours (Long-Rest benefits skipped at 0 HP)");
            }
            else
            {
                lines.Add(
                    $"{member.Name}: HP {FormatHp(member.CurrentHp, member.MaxHp)} -> {member.MaxHp}/{member.MaxHp}; " +
                    $"Hit Dice {member.HitDiceRemaining}/{Math.Max(member.HitDiceTotal, member.HitDiceRemaining)} -> {member.HitDiceTotal}/{member.HitDiceTotal}; " +
                    $"Exhaustion {member.Exhaustion} -> {Math.Max(0, member.Exhaustion - 1)}; spell slots and Long-Rest features restored");
            }
        }

        return lines;
    }

    /// <summary>Builds Long Rest confirmation lines.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="personalChoiceLines">Per-character prepared spell / Weapon Mastery choice lines.</param>
    /// <param name="coopVote">Whether the rest opens a co-op party vote.</param>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildLongRestConfirmationLines(
        GameSnapshotResponse snapshot,
        IReadOnlyList<string> personalChoiceLines,
        bool coopVote)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(personalChoiceLines);
        var extraWakeHours = snapshot.ActiveParty.Count(member => !member.IsDead && member.CurrentHp <= 0);
        var durationNote = extraWakeHours > 0
            ? " (+1d4 hours per Stable 0-HP member woken)"
            : string.Empty;
        var lines = new List<string>
        {
            "Long Rest (8 hours)",
            $"Clock: {FormatClock(snapshot.ElapsedSeconds)} -> {FormatClock(snapshot.ElapsedSeconds + (8 * 3600))} (+8h){durationNote}",
            "Next Long Rest: at least 16 hours must pass after this rest completes.",
        };
        if (personalChoiceLines.Count > 0)
        {
            lines.Add("Personal choices:");
            lines.AddRange(personalChoiceLines.Select(line => $"  {line}"));
        }
        else
        {
            lines.Add("Personal choices: none (prepared spells and Weapon Mastery remain unchanged).");
        }

        lines.Add("Party effects:");
        lines.AddRange(BuildLongRestPartyEffectLines(snapshot).Select(line => $"  {line}"));
        if (coopVote)
        {
            lines.Add("Co-op: this opens a party vote. Each approving player chooses their own prepared spells and optional Weapon Mastery swap.");
        }

        lines.AddRange(BuildRestInterruptionRulesLines());
        return lines;
    }

    /// <summary>Builds the SRD interruption/resume rule summary shown in rest confirmations.</summary>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildRestInterruptionRulesLines()
        => new[]
        {
            "Interruption rules:",
            "  Short Rest interrupted by rolling Initiative, a non-cantrip spell, or damage grants no benefits.",
            "  Long Rest interrupted by Initiative, a non-cantrip spell, damage, or 1 hour of walking/physical exertion resumes with +1 hour required per interruption; at least 1 hour rested first grants Short Rest benefits.",
        };

    /// <summary>Builds confirmation lines for waiting to regain consciousness from Stable 0 HP.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="member">Controlled stable member.</param>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildWaitRecoveryConfirmationLines(
        GameSnapshotResponse snapshot,
        GamePartyMemberSnapshotMessage member)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(member);
        return new[]
        {
            $"Wait to Regain Consciousness: {member.Name}",
            $"Clock: {FormatClock(snapshot.ElapsedSeconds)} + 1d4 hours (1-4 hours, rolled by the server)",
            $"HP {FormatHp(member.CurrentHp, member.MaxHp)} -> 1/{member.MaxHp}; Unconscious and Prone conditions removed.",
            "Only available out of combat; party members can still vote on shared-time proposals while waiting.",
        };
    }

    /// <summary>Builds the Party Defeated summary shown to all players.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="latestCheckpoint">Latest owned checkpoint save, if any.</param>
    /// <param name="isHost">Whether the viewer controls save/reload.</param>
    /// <param name="isCoop">Whether this is a co-op session.</param>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildDefeatSummaryLines(
        GameSnapshotResponse snapshot,
        SaveSlotMessage? latestCheckpoint,
        bool isHost,
        bool isCoop)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var lines = new List<string>
        {
            "All active party members have died.",
            $"Scene: {(string.IsNullOrWhiteSpace(snapshot.SceneName) ? "unknown" : snapshot.SceneName)} | Clock {FormatClock(snapshot.ElapsedSeconds)}",
            "Party:",
        };
        foreach (var member in snapshot.ActiveParty)
        {
            var status = FormatPartyMemberLifeStatus(member, inCombat: false);
            lines.Add($"  {member.Name}: HP {FormatHp(member.CurrentHp, member.MaxHp)}" + (string.IsNullOrWhiteSpace(status) ? string.Empty : $" | {status}"));
        }

        if (latestCheckpoint is not null)
        {
            var kind = latestCheckpoint.LastSaveWasAutosave ? "Autosave" : "Manual";
            var updated = latestCheckpoint.UpdatedAtTicks > 0
                ? new DateTime(latestCheckpoint.UpdatedAtTicks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                : "unknown time";
            lines.Add($"Latest checkpoint: {latestCheckpoint.DisplayName} [{kind}] updated {updated}, playtime {TuiSaveSlots.FormatPlaytime(latestCheckpoint.ElapsedSeconds)}");
        }
        else if (!isHost)
        {
            lines.Add("Latest checkpoint: managed by host (host controls reload).");
        }
        else
        {
            lines.Add("Latest checkpoint: none found.");
        }

        lines.Add("Defeat was NOT saved. No autosave or manual save was written for this defeat.");
        if (!isHost)
        {
            lines.Add("Waiting for the host to reload a save or end the session.");
        }
        else if (isCoop)
        {
            lines.Add("Retry from Last Save ends this session for everyone and opens a co-op Resume Lobby for the checkpoint.");
        }
        else
        {
            lines.Add("Retry from Last Save reloads the latest checkpoint.");
        }

        return lines;
    }

    /// <summary>Compares two spell-id lists case-insensitively ignoring order.</summary>
    /// <param name="first">First list.</param>
    /// <param name="second">Second list.</param>
    /// <returns>True when both contain the same ids.</returns>
    public static bool SameSpellSet(IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return first.Count == second.Count &&
               new HashSet<string>(first, StringComparer.OrdinalIgnoreCase).SetEquals(second);
    }

    /// <summary>Formats elapsed seconds as a compact duration string.</summary>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>Formatted duration.</returns>
    public static string FormatDuration(long seconds)
    {
        var totalMinutes = Math.Max(0, seconds + 59) / 60;
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;
        if (hours <= 0)
        {
            return $"{minutes}m";
        }

        return minutes == 0 ? $"{hours}h" : $"{hours}h {minutes:00}m";
    }

    /// <summary>Formats elapsed seconds using the TUI header clock format.</summary>
    /// <param name="seconds">Elapsed seconds.</param>
    /// <returns>Formatted clock.</returns>
    public static string FormatClock(long seconds)
        => TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);

    /// <summary>Formats HP as current/max.</summary>
    /// <param name="current">Current HP.</param>
    /// <param name="max">Max HP.</param>
    /// <returns>HP text.</returns>
    public static string FormatHp(int current, int max)
        => $"{current}/{max}";
}

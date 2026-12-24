// <copyright file="LevelUpFlow.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>Transport used by the level-up flow controller.</summary>
internal interface ILevelUpTransport
{
    /// <summary>Requests level-up options for the controlled character.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="gameId">Game id.</param>
    /// <returns>Options response or error.</returns>
    Task<object> GetOptionsAsync(Guid playerId, Guid gameId);

    /// <summary>Requests a non-mutating preview for a draft selection.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="gameId">Game id.</param>
    /// <param name="selection">Draft selection.</param>
    /// <returns>Preview response or error.</returns>
    Task<object> PreviewAsync(Guid playerId, Guid gameId, LevelUpSelectionMessage selection);

    /// <summary>Commits a level-up selection.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="gameId">Game id.</param>
    /// <param name="selection">Selection to commit.</param>
    /// <returns>Action response or error.</returns>
    Task<object> CommitAsync(Guid playerId, Guid gameId, LevelUpSelectionMessage selection);
}

/// <summary>Level-up transport backed by the TUI game server client.</summary>
internal sealed class ClientLevelUpTransport : ILevelUpTransport
{
    private readonly GameServerClient client;

    /// <summary>Initializes a new instance of the <see cref="ClientLevelUpTransport"/> class.</summary>
    /// <param name="client">Connected game server client.</param>
    public ClientLevelUpTransport(GameServerClient client)
    {
        this.client = client;
    }

    /// <inheritdoc/>
    public Task<object> GetOptionsAsync(Guid playerId, Guid gameId)
        => this.client.SendAsync(new GetLevelUpOptionsRequest { PlayerId = playerId, GameId = gameId });

    /// <inheritdoc/>
    public Task<object> PreviewAsync(Guid playerId, Guid gameId, LevelUpSelectionMessage selection)
        => this.client.SendAsync(new PreviewLevelUpRequest { PlayerId = playerId, GameId = gameId, Selection = selection });

    /// <inheritdoc/>
    public Task<object> CommitAsync(Guid playerId, Guid gameId, LevelUpSelectionMessage selection)
        => this.client.SendAsync(new LevelUpCharacterRequest { PlayerId = playerId, GameId = gameId, Selection = selection });
}

/// <summary>Phase of the level-up flow.</summary>
internal enum LevelUpFlowPhase
{
    /// <summary>Not started.</summary>
    Idle,

    /// <summary>Prompting for a choice group.</summary>
    Choosing,

    /// <summary>Waiting for Confirm/Back/Cancel.</summary>
    Confirm,

    /// <summary>Level-up committed.</summary>
    Completed,

    /// <summary>Level-up abandoned without changes.</summary>
    Cancelled,

    /// <summary>Flow could not start or continue due to an error.</summary>
    Error,
}

/// <summary>Selection input applied to the current level-up choice group.</summary>
/// <param name="HitPointGainMode">Selected HP mode (0 fixed, 1 rolled).</param>
/// <param name="SubclassId">Selected subclass id.</param>
/// <param name="AbilityScoreIncreases">Selected ASI allocation.</param>
/// <param name="FeatId">Selected feat id.</param>
/// <param name="FeatAbilityIncrease">Selected feat ability increase ability name.</param>
/// <param name="FeatureChoices">Selected options for the current feature choice group.</param>
/// <param name="Cantrips">Selected cantrip ids.</param>
/// <param name="Spellbook">Selected spellbook spell ids.</param>
/// <param name="PreparedSpells">Selected prepared spell ids.</param>
/// <param name="Invocations">Selected invocation ids.</param>
/// <param name="SubChoices">Selected sub-choice ids.</param>
internal sealed record LevelUpStepChoice(
    int? HitPointGainMode = null,
    string? SubclassId = null,
    Dictionary<string, int>? AbilityScoreIncreases = null,
    string? FeatId = null,
    string? FeatAbilityIncrease = null,
    string[]? FeatureChoices = null,
    string[]? Cantrips = null,
    string[]? Spellbook = null,
    string[]? PreparedSpells = null,
    string[]? Invocations = null,
    string[]? SubChoices = null);

/// <summary>Testable controller for the TUI step-by-step level-up wizard.</summary>
internal sealed class LevelUpFlowController
{
    private readonly Guid playerId;
    private readonly Guid gameId;
    private readonly ILevelUpTransport transport;
    private readonly Stack<(LevelUpSelectionMessage Draft, string GroupKey)> history = new();
    private LevelUpSelectionMessage draft = new();

    /// <summary>Initializes a new instance of the <see cref="LevelUpFlowController"/> class.</summary>
    /// <param name="playerId">Player id.</param>
    /// <param name="gameId">Game id.</param>
    /// <param name="transport">Level-up transport.</param>
    public LevelUpFlowController(Guid playerId, Guid gameId, ILevelUpTransport transport)
    {
        this.playerId = playerId;
        this.gameId = gameId;
        this.transport = transport;
    }

    /// <summary>Gets options response once loaded.</summary>
    public LevelUpOptionsResponse? Options { get; private set; }

    /// <summary>Gets latest preview response.</summary>
    public LevelUpPreviewResponse? Preview { get; private set; }

    /// <summary>Gets current choice group being prompted (if any).</summary>
    public LevelUpChoiceGroupMessage? CurrentGroup { get; private set; }

    /// <summary>Gets current flow phase.</summary>
    public LevelUpFlowPhase Phase { get; private set; } = LevelUpFlowPhase.Idle;

    /// <summary>Gets last error message, if any.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Gets commit failure message shown on Confirm, if any.</summary>
    public string? CommitFailureMessage { get; private set; }

    /// <summary>Gets successful commit message, if completed.</summary>
    public string? CommitMessage { get; private set; }

    /// <summary>Gets snapshot returned by a successful commit.</summary>
    public GameSnapshotResponse? CommitSnapshot { get; private set; }

    /// <summary>Gets whether a previous step can be restored.</summary>
    public bool CanGoBack => this.history.Count > 0;

    /// <summary>Gets preview validation errors.</summary>
    public IReadOnlyList<LevelUpValidationErrorMessage> Errors
        => this.Preview?.Errors ?? Array.Empty<LevelUpValidationErrorMessage>();

    /// <summary>Gets explicit skipped unstructured choice notes.</summary>
    public IReadOnlyList<string> SkippedChoiceNotes
        => this.Preview?.SkippedChoiceNotes ?? this.Options?.SkippedChoiceNotes ?? Array.Empty<string>();

    /// <summary>Gets a defensive copy of the current draft selection.</summary>
    public LevelUpSelectionMessage Draft => CloneSelection(this.draft);

    /// <summary>Loads options and initial preview.</summary>
    /// <returns>True when the flow started; otherwise false with <see cref="ErrorMessage"/> set.</returns>
    public async Task<bool> StartAsync()
    {
        this.history.Clear();
        this.draft = new LevelUpSelectionMessage();
        this.Preview = null;
        this.CurrentGroup = null;
        this.ErrorMessage = null;
        this.CommitFailureMessage = null;
        this.CommitMessage = null;
        this.CommitSnapshot = null;
        this.Phase = LevelUpFlowPhase.Idle;
        var response = await this.transport.GetOptionsAsync(this.playerId, this.gameId);
        if (response is not LevelUpOptionsResponse options)
        {
            this.Fail(DescribeError(response));
            return false;
        }

        this.Options = options;
        var started = await this.RefreshPreviewAsync(preferredGroupKey: null);
        if (!started)
        {
            return false;
        }

        if (this.Preview is { CanCommit: true, PendingGroups.Length: 0 } && this.Errors.Count == 0)
        {
            this.Phase = LevelUpFlowPhase.Confirm;
            this.CurrentGroup = null;
        }
        else
        {
            this.Phase = LevelUpFlowPhase.Choosing;
            this.CurrentGroup = this.Preview?.PendingGroups.FirstOrDefault();
            if (this.CurrentGroup is null)
            {
                this.Fail("No level-up choice steps are available.");
                return false;
            }
        }

        return true;
    }

    /// <summary>Applies a complete selection for the current choice group and refreshes preview.</summary>
    /// <param name="choice">Selection input for the current group.</param>
    /// <returns>True when preview succeeded and the flow advanced or stayed on the group with validation errors.</returns>
    public async Task<bool> ApplyCurrentGroupAsync(LevelUpStepChoice choice)
    {
        var group = this.CurrentGroup;
        if (group is null || this.Phase != LevelUpFlowPhase.Choosing)
        {
            this.ErrorMessage = "No level-up step is active.";
            return false;
        }

        var previous = CloneSelection(this.draft);
        var updated = CloneSelection(this.draft);
        switch ((LevelUpChoiceKind)group.Kind)
        {
            case LevelUpChoiceKind.HitPointGain:
                updated.HitPointGainMode = choice.HitPointGainMode;
                break;
            case LevelUpChoiceKind.Subclass:
                updated.SubclassId = choice.SubclassId;
                break;
            case LevelUpChoiceKind.AbilityScoreIncreaseOrFeat:
                if (!string.IsNullOrWhiteSpace(choice.FeatId))
                {
                    updated.FeatId = choice.FeatId;
                    updated.FeatAbilityIncrease = choice.FeatAbilityIncrease;
                    updated.AbilityScoreIncreases = null;
                }
                else if (choice.AbilityScoreIncreases is not null)
                {
                    updated.AbilityScoreIncreases = new Dictionary<string, int>(choice.AbilityScoreIncreases, StringComparer.OrdinalIgnoreCase);
                    updated.FeatId = null;
                    updated.FeatAbilityIncrease = null;
                }

                break;
            case LevelUpChoiceKind.FeatureChoice:
                updated.FeatureChoices = updated.FeatureChoices is null
                    ? new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string[]>(updated.FeatureChoices, StringComparer.OrdinalIgnoreCase);
                updated.FeatureChoices[group.Key] = choice.FeatureChoices ?? Array.Empty<string>();
                break;
            case LevelUpChoiceKind.Cantrips:
                updated.CantripChoices = choice.Cantrips;
                break;
            case LevelUpChoiceKind.Spellbook:
                updated.SpellbookChoices = choice.Spellbook;
                break;
            case LevelUpChoiceKind.PreparedSpells:
                updated.PreparedSpellChoices = choice.PreparedSpells;
                break;
            case LevelUpChoiceKind.Invocations:
                updated.InvocationChoices = choice.Invocations;
                break;
            case LevelUpChoiceKind.OptionSubChoice:
                updated.SubChoices = updated.SubChoices is null
                    ? new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string[]>(updated.SubChoices, StringComparer.OrdinalIgnoreCase);
                updated.SubChoices[group.Key] = choice.SubChoices ?? Array.Empty<string>();
                break;
        }

        var shouldPushHistory = this.history.Count == 0 || !string.Equals(this.history.Peek().GroupKey, group.Key, StringComparison.OrdinalIgnoreCase);
        if (shouldPushHistory)
        {
            this.history.Push((previous, group.Key));
        }

        this.draft = updated;
        var response = await this.transport.PreviewAsync(this.playerId, this.gameId, CloneSelection(this.draft));
        if (response is not LevelUpPreviewResponse preview)
        {
            if (shouldPushHistory)
            {
                this.history.Pop();
            }

            this.draft = previous;
            this.ErrorMessage = DescribeError(response);
            return false;
        }

        this.Preview = preview;
        this.ErrorMessage = null;
        this.CommitFailureMessage = null;
        if (preview.Errors.Length == 0 && preview.PendingGroups.Length == 0 && preview.CanCommit)
        {
            this.Phase = LevelUpFlowPhase.Confirm;
            this.CurrentGroup = null;
        }
        else if (preview.Errors.Length == 0)
        {
            this.Phase = LevelUpFlowPhase.Choosing;
            this.CurrentGroup = preview.PendingGroups.FirstOrDefault();
            if (this.CurrentGroup is null)
            {
                this.Fail("Level-up choices are incomplete.");
                return false;
            }
        }
        else
        {
            // Keep the player on the group that produced validation errors so they can correct it.
            this.Phase = LevelUpFlowPhase.Choosing;
        }

        return true;
    }

    /// <summary>Reverts the most recent completed step and refreshes preview.</summary>
    /// <returns>True when back succeeded; false when there is no previous step or preview failed.</returns>
    public async Task<bool> BackAsync()
    {
        if (this.history.Count == 0)
        {
            return false;
        }

        var (previousDraft, groupKey) = this.history.Pop();
        var currentDraft = this.draft;
        this.draft = previousDraft;
        var result = await this.RefreshPreviewAsync(groupKey);
        if (!result)
        {
            this.draft = currentDraft;
            this.history.Push((previousDraft, groupKey));
            return false;
        }

        this.CommitFailureMessage = null;
        this.ErrorMessage = null;
        if (this.Preview is { CanCommit: true, PendingGroups.Length: 0 } && this.Errors.Count == 0)
        {
            this.Phase = LevelUpFlowPhase.Confirm;
            this.CurrentGroup = null;
        }
        else
        {
            this.Phase = LevelUpFlowPhase.Choosing;
            this.CurrentGroup = this.Preview?.PendingGroups.FirstOrDefault(g => string.Equals(g.Key, groupKey, StringComparison.OrdinalIgnoreCase))
                ?? this.Preview?.PendingGroups.FirstOrDefault();
            if (this.CurrentGroup is null)
            {
                this.Fail("Could not restore the previous level-up step.");
                return false;
            }
        }

        return true;
    }

    /// <summary>Commits the draft while on the Confirm screen.</summary>
    /// <returns>True when commit succeeded; false on failure with <see cref="CommitFailureMessage"/> set.</returns>
    public async Task<bool> ConfirmAsync()
    {
        if (this.Phase != LevelUpFlowPhase.Confirm)
        {
            this.ErrorMessage = "Level-up is not ready to confirm.";
            return false;
        }

        var response = await this.transport.CommitAsync(this.playerId, this.gameId, CloneSelection(this.draft));
        if (response is GameActionResponse action)
        {
            if (!action.Success)
            {
                this.CommitFailureMessage = action.Message;
                this.ErrorMessage = action.Message;
                return false;
            }

            this.CommitFailureMessage = null;
            this.ErrorMessage = null;
            this.CommitMessage = action.Message;
            this.CommitSnapshot = action.Snapshot;
            this.Phase = LevelUpFlowPhase.Completed;
            this.CurrentGroup = null;
            return true;
        }

        this.CommitFailureMessage = DescribeError(response);
        this.ErrorMessage = this.CommitFailureMessage;
        return false;
    }

    /// <summary>Abandons the level-up flow without sending a commit.</summary>
    public void Cancel()
    {
        this.Phase = LevelUpFlowPhase.Cancelled;
        this.CurrentGroup = null;
        this.CommitFailureMessage = null;
        this.ErrorMessage = null;
    }

    private async Task<bool> RefreshPreviewAsync(string? preferredGroupKey)
    {
        var response = await this.transport.PreviewAsync(this.playerId, this.gameId, CloneSelection(this.draft));
        if (response is not LevelUpPreviewResponse preview)
        {
            this.Fail(DescribeError(response));
            return false;
        }

        this.Preview = preview;
        if (preferredGroupKey is not null)
        {
            this.CurrentGroup = preview.PendingGroups.FirstOrDefault(g => string.Equals(g.Key, preferredGroupKey, StringComparison.OrdinalIgnoreCase))
                ?? preview.PendingGroups.FirstOrDefault();
        }

        return true;
    }

    private void Fail(string message)
    {
        this.ErrorMessage = message;
        this.Phase = LevelUpFlowPhase.Error;
    }

    private static string DescribeError(object response)
        => response switch
        {
            LobbyErrorEvent error => $"Error ({error.Code}): {error.Message}",
            GameActionResponse action => action.Message,
            _ => $"Unexpected response: {response.GetType().Name}",
        };

    private static LevelUpSelectionMessage CloneSelection(LevelUpSelectionMessage source)
        => new()
        {
            HitPointGainMode = source.HitPointGainMode,
            SubclassId = source.SubclassId,
            AbilityScoreIncreases = source.AbilityScoreIncreases is null
                ? null
                : new Dictionary<string, int>(source.AbilityScoreIncreases, StringComparer.OrdinalIgnoreCase),
            FeatId = source.FeatId,
            FeatAbilityIncrease = source.FeatAbilityIncrease,
            FeatureChoices = source.FeatureChoices is null
                ? null
                : source.FeatureChoices.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ToArray(), StringComparer.OrdinalIgnoreCase),
            CantripChoices = source.CantripChoices?.ToArray(),
            PreparedSpellChoices = source.PreparedSpellChoices?.ToArray(),
            SpellbookChoices = source.SpellbookChoices?.ToArray(),
            InvocationChoices = source.InvocationChoices?.ToArray(),
            SubChoices = source.SubChoices is null
                ? null
                : source.SubChoices.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ToArray(), StringComparer.OrdinalIgnoreCase),
        };
}

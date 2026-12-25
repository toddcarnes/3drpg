// <copyright file="CreationFlow.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>Transport used by the guided character-creation controller.</summary>
internal interface ICreationTransport
{
    /// <summary>Starts a new creation draft.</summary>
    /// <param name="playerId">Creating player id.</param>
    /// <returns>Step response or error.</returns>
    Task<object> StartAsync(Guid playerId);

    /// <summary>Submits a creation choice/navigation request.</summary>
    /// <param name="request">Choice request.</param>
    /// <returns>Step, created, or error response.</returns>
    Task<object> SubmitAsync(CreationChoiceRequest request);

    /// <summary>Requests a non-mutating preview for a candidate choice.</summary>
    /// <param name="request">Preview request.</param>
    /// <returns>Preview response or error.</returns>
    Task<object> PreviewAsync(PreviewCreationRequest request);

    /// <summary>Requests a rolled ability score preview.</summary>
    /// <param name="request">Roll request.</param>
    /// <returns>Roll response or error.</returns>
    Task<object> RollScoresAsync(CreationRollScoresRequest request);

    /// <summary>Requests content-aware name suggestions.</summary>
    /// <param name="request">Name suggestion request.</param>
    /// <returns>Name suggestion response or error.</returns>
    Task<object> SuggestNamesAsync(CreationNameSuggestionsRequest request);

    /// <summary>Finalizes a reviewed draft.</summary>
    /// <param name="request">Finalize request.</param>
    /// <returns>Created message or error.</returns>
    Task<object> FinalizeAsync(CreationFinalizeRequest request);

    /// <summary>Cancels a draft.</summary>
    /// <param name="request">Cancel request.</param>
    /// <returns>Cancellation message or error.</returns>
    Task<object> CancelAsync(CreationCancelRequest request);
}

/// <summary>Creation transport backed by the TUI game server client.</summary>
internal sealed class ClientCreationTransport : ICreationTransport
{
    private readonly GameServerClient client;

    /// <summary>Initializes a new instance of the <see cref="ClientCreationTransport"/> class.</summary>
    /// <param name="client">Connected game server client.</param>
    public ClientCreationTransport(GameServerClient client)
    {
        this.client = client;
    }

    /// <inheritdoc/>
    public Task<object> StartAsync(Guid playerId)
        => this.client.SendAsync(new CreationStartRequest { PlayerId = playerId });

    /// <inheritdoc/>
    public Task<object> SubmitAsync(CreationChoiceRequest request)
        => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> PreviewAsync(PreviewCreationRequest request)
        => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> RollScoresAsync(CreationRollScoresRequest request)
        => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> SuggestNamesAsync(CreationNameSuggestionsRequest request)
        => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> FinalizeAsync(CreationFinalizeRequest request)
        => this.client.SendAsync(request);

    /// <inheritdoc/>
    public Task<object> CancelAsync(CreationCancelRequest request)
        => this.client.SendAsync(request);
}

/// <summary>Testable controller for the guided TUI character-creation flow.</summary>
internal sealed class CreationFlowController
{
    private readonly Guid playerId;
    private readonly ICreationTransport transport;

    /// <summary>Initializes a new instance of the <see cref="CreationFlowController"/> class.</summary>
    /// <param name="playerId">Creating player id.</param>
    /// <param name="transport">Creation transport.</param>
    public CreationFlowController(Guid playerId, ICreationTransport transport)
    {
        this.playerId = playerId;
        this.transport = transport;
    }

    /// <summary>Gets current server step response.</summary>
    public CreationStepResponse? CurrentStep { get; private set; }

    /// <summary>Gets latest server-derived preview.</summary>
    public CreationPreviewMessage? Preview => this.CurrentStep?.Preview;

    /// <summary>Gets created character once finalized.</summary>
    public CharacterCreatedMessage? Created { get; private set; }

    /// <summary>Gets whether the draft was cancelled.</summary>
    public bool IsCancelled { get; private set; }

    /// <summary>Gets last error message.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>Gets whether the draft is on the Review step.</summary>
    public bool IsReview => string.Equals(this.CurrentStep?.StepName, "Review", StringComparison.Ordinal);

    /// <summary>Starts or restarts creation and loads the first step.</summary>
    /// <returns>True when started.</returns>
    public async Task<bool> StartAsync()
    {
        this.CurrentStep = null;
        this.Created = null;
        this.IsCancelled = false;
        this.ErrorMessage = null;
        var response = await this.transport.StartAsync(this.playerId);
        if (response is CreationStepResponse step)
        {
            this.CurrentStep = step;
            return true;
        }

        this.ErrorMessage = DescribeError(response);
        return false;
    }

    /// <summary>Submits a creation choice or navigation command.</summary>
    /// <param name="request">Choice request; player id is filled automatically.</param>
    /// <returns>True when the server accepted it.</returns>
    public async Task<bool> SubmitAsync(CreationChoiceRequest request)
    {
        request.PlayerId = this.playerId;
        var response = await this.transport.SubmitAsync(request);
        this.ErrorMessage = null;
        switch (response)
        {
            case CreationStepResponse step:
                this.CurrentStep = step;
                return true;
            case CharacterCreatedMessage created:
                this.Created = created;
                return true;
            case CreationCancelledMessage:
                this.IsCancelled = true;
                return true;
            default:
                this.ErrorMessage = DescribeError(response);
                return false;
        }
    }

    /// <summary>Requests a non-mutating preview for a candidate choice.</summary>
    /// <param name="candidate">Candidate choice.</param>
    /// <returns>Preview response.</returns>
    public async Task<PreviewCreationResponse> PreviewChoiceAsync(CreationChoiceRequest candidate)
    {
        candidate.PlayerId = this.playerId;
        var response = await this.transport.PreviewAsync(new PreviewCreationRequest
        {
            PlayerId = this.playerId,
            Choice = candidate,
        });
        if (response is PreviewCreationResponse preview)
        {
            return preview;
        }

        return new PreviewCreationResponse
        {
            Success = false,
            Code = "preview_failed",
            Message = DescribeError(response),
        };
    }

    /// <summary>Requests a non-mutating preview of the current draft.</summary>
    /// <returns>Preview response.</returns>
    public async Task<PreviewCreationResponse> PreviewCurrentAsync()
    {
        var response = await this.transport.PreviewAsync(new PreviewCreationRequest { PlayerId = this.playerId });
        return response as PreviewCreationResponse ?? new PreviewCreationResponse
        {
            Success = false,
            Code = "preview_failed",
            Message = DescribeError(response),
        };
    }

    /// <summary>Rolls a server-side ability score set without committing it.</summary>
    /// <returns>Roll response.</returns>
    public async Task<CreationRollScoresResponse> RollScoresAsync()
    {
        var response = await this.transport.RollScoresAsync(new CreationRollScoresRequest { PlayerId = this.playerId });
        return response as CreationRollScoresResponse ?? new CreationRollScoresResponse
        {
            Success = false,
            Code = "roll_failed",
            Message = DescribeError(response),
        };
    }

    /// <summary>Requests fresh content-aware character name suggestions.</summary>
    /// <returns>Name suggestion response.</returns>
    public async Task<CreationNameSuggestionsResponse> SuggestNamesAsync()
    {
        var response = await this.transport.SuggestNamesAsync(new CreationNameSuggestionsRequest { PlayerId = this.playerId });
        return response as CreationNameSuggestionsResponse ?? new CreationNameSuggestionsResponse
        {
            Success = false,
            Code = "suggestions_failed",
            Message = DescribeError(response),
        };
    }

    /// <summary>Explicitly finalizes the reviewed draft.</summary>
    /// <returns>True when the character was created.</returns>
    public async Task<bool> FinalizeAsync()
    {
        this.ErrorMessage = null;
        var response = await this.transport.FinalizeAsync(new CreationFinalizeRequest { PlayerId = this.playerId });
        if (response is CharacterCreatedMessage created)
        {
            this.Created = created;
            return true;
        }

        this.ErrorMessage = DescribeError(response);
        return false;
    }

    /// <summary>Cancels the draft.</summary>
    /// <returns>True when cancellation was acknowledged.</returns>
    public async Task<bool> CancelAsync()
    {
        var response = await this.transport.CancelAsync(new CreationCancelRequest { PlayerId = this.playerId });
        this.CurrentStep = null;
        this.IsCancelled = response is CreationCancelledMessage;
        this.ErrorMessage = this.IsCancelled ? null : DescribeError(response);
        return this.IsCancelled;
    }

    /// <summary>Navigates backward one creation step.</summary>
    /// <returns>True when accepted.</returns>
    public Task<bool> NavigateBackAsync()
        => this.SubmitAsync(new CreationChoiceRequest { Kind = 8 });

    /// <summary>Navigates to an explicit earlier creation step.</summary>
    /// <param name="targetStep">Target step integer value.</param>
    /// <returns>True when accepted.</returns>
    public Task<bool> NavigateToStepAsync(int targetStep)
        => this.SubmitAsync(new CreationChoiceRequest { Kind = 9, TargetStep = targetStep });

    private static string DescribeError(object response)
    {
        return response switch
        {
            CreationErrorResponse error => $"{error.Code}: {error.Message}",
            LobbyErrorEvent lobbyError => $"{lobbyError.Code}: {lobbyError.Message}",
            PreviewCreationResponse previewError => $"{previewError.Code ?? "error"}: {previewError.Message ?? "Request failed."}",
            CreationRollScoresResponse rollError => $"{rollError.Code ?? "error"}: {rollError.Message ?? "Request failed."}",
            CreationNameSuggestionsResponse suggestError => $"{suggestError.Code ?? "error"}: {suggestError.Message ?? "Request failed."}",
            _ => $"Unexpected creation response '{response.GetType().Name}'.",
        };
    }
}

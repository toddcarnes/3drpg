// <copyright file="CharacterCreationService.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using System.Security.Cryptography;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;

/// <summary>Result of a character creation service request.</summary>
/// <param name="Success">Whether the request succeeded.</param>
/// <param name="Cancelled">Whether the request cancelled a draft.</param>
/// <param name="Step">Current step progress/options when applicable.</param>
/// <param name="Confirmed">Selection confirmation when a choice was accepted.</param>
/// <param name="Created">Completed character message when creation finished.</param>
/// <param name="Error">Structured error when failed.</param>
/// <param name="Party">Party update broadcast after completion.</param>
/// <param name="State">Authoritative game state after the request.</param>
public sealed record CharacterCreationUpdate(
    bool Success,
    bool Cancelled,
    CreationStepResponse? Step,
    CreationSelectionConfirmed? Confirmed,
    CharacterCreatedMessage? Created,
    CreationErrorResponse? Error,
    PartyUpdatedMessage? Party,
    GameState State);

/// <summary>
/// Server-authoritative character creation orchestration: per-player in-memory drafts,
/// validation through Core rules, immediate save on completion, and party placement.
/// </summary>
public sealed class CharacterCreationService
{
    private readonly IContentLoader contentLoader;
    private readonly ISaveManager? saveManager;
    private readonly bool isSolo;
    private readonly Dictionary<Guid, CreationState> drafts = new();
    private readonly SemaphoreSlim gate = new(1, 1);
    private RngState rng;

    /// <summary>
    /// Initializes a new instance of the <see cref="CharacterCreationService"/> class.
    /// </summary>
    /// <param name="contentLoader">Content loader (read during each request for dev hot reload).</param>
    /// <param name="initialState">Initial authoritative game state for the session.</param>
    /// <param name="saveManager">Optional immediate save manager.</param>
    /// <param name="isSolo">Whether the session is solo (affects party auto-activation).</param>
    /// <param name="rng">Optional deterministic RNG state; random session seed is generated when null.</param>
    public CharacterCreationService(
        IContentLoader contentLoader,
        GameState initialState,
        ISaveManager? saveManager = null,
        bool isSolo = true,
        RngState? rng = null)
    {
        this.contentLoader = contentLoader ?? throw new ArgumentNullException(nameof(contentLoader));
        this.State = initialState ?? throw new ArgumentNullException(nameof(initialState));
        this.saveManager = saveManager;
        this.isSolo = isSolo;
        this.rng = rng ?? CreateRandomRng();
    }

    /// <summary>Gets current authoritative game state.</summary>
    public GameState State { get; private set; }

    /// <summary>Gets whether creation is blocked because combat is active.</summary>
    public bool IsCombatActive => this.State.ActiveCombat is not null;

    /// <summary>Gets number of active in-memory drafts.</summary>
    public int DraftCount => this.drafts.Count;

    /// <summary>Gets whether a player has an active draft.</summary>
    /// <param name="playerId">Player id.</param>
    /// <returns>True when a draft exists.</returns>
    public bool HasDraft(Guid playerId) => this.drafts.ContainsKey(playerId);

    /// <summary>
    /// Starts or resets a player's character creation draft and returns step 1 options.
    /// </summary>
    /// <param name="playerId">Creating player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Creation update with current step.</returns>
    public async Task<CharacterCreationUpdate> StartCreationAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (this.IsCombatActive)
            {
                return this.ErrorResult("combat_active", "Character creation is blocked during combat.");
            }

            var content = await this.contentLoader.LoadAsync(cancellationToken);
            var draft = CharacterCreationRules.CreateDraft(playerId);
            this.drafts[playerId] = draft;
            return new CharacterCreationUpdate(true, false, this.BuildStep(playerId, draft, content), null, null, null, null, this.State);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Applies a creation choice or navigation command, auto-completing on the final step when named.
    /// </summary>
    /// <param name="playerId">Creating player id.</param>
    /// <param name="choice">Choice/command.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Creation update, error, or completed character.</returns>
    public async Task<CharacterCreationUpdate> SubmitChoiceAsync(
        Guid playerId,
        CreationChoice choice,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(choice);
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (this.IsCombatActive)
            {
                return this.ErrorResult("combat_active", "Character creation is blocked during combat.");
            }

            if (!this.drafts.TryGetValue(playerId, out var draft))
            {
                return this.ErrorResult("no_active_creation", "No active creation draft for this player.");
            }

            var content = await this.contentLoader.LoadAsync(cancellationToken);
            var previousStep = draft.CurrentStep;
            var result = CharacterCreationRules.ApplyChoice(draft, choice, content, this.rng);
            this.rng = result.Rng;
            if (!result.Success)
            {
                return new CharacterCreationUpdate(
                    false,
                    false,
                    null,
                    null,
                    null,
                    new CreationErrorResponse { Code = result.Error?.Code ?? "invalid_selection", Message = result.Error?.Message ?? "Invalid creation choice." },
                    null,
                    this.State);
            }

            this.drafts[playerId] = result.State;
            var advanced = result.State.CurrentStep != previousStep ||
                           result.State.Completed.Count > draft.Completed.Count;
            var confirmation = new CreationSelectionConfirmed
            {
                PlayerId = playerId,
                Step = (int)result.State.CurrentStep,
                StepNumber = CharacterCreationRules.GetStepNumber(result.State.CurrentStep),
                StepName = result.State.CurrentStep.ToString(),
                Advanced = advanced,
                IsComplete = result.State.IsReadyToComplete,
            };
            return new CharacterCreationUpdate(
                true,
                false,
                this.BuildStep(playerId, result.State, content),
                confirmation,
                null,
                null,
                null,
                this.State);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Explicitly finalizes a reviewed draft, creating, placing, and saving the character.
    /// </summary>
    /// <param name="playerId">Creating player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Creation update with created character/party when successful.</returns>
    public async Task<CharacterCreationUpdate> FinalizeAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (this.IsCombatActive)
            {
                return this.ErrorResult("combat_active", "Character creation is blocked during combat.");
            }

            if (!this.drafts.TryGetValue(playerId, out var draft))
            {
                return this.ErrorResult("no_active_creation", "No active creation draft for this player.");
            }

            if (!draft.IsReadyToComplete || draft.CurrentStep != CreationStep.Review || string.IsNullOrWhiteSpace(draft.CharacterName))
            {
                return this.ErrorResult("review_required", "Complete the review step before creating the character.");
            }

            var content = await this.contentLoader.LoadAsync(cancellationToken);
            var completed = CharacterCreationRules.Complete(draft, content, this.rng, Guid.NewGuid());
            if (!completed.Success || completed.Character is null || completed.Sheet is null)
            {
                return new CharacterCreationUpdate(
                    false,
                    false,
                    null,
                    null,
                    null,
                    new CreationErrorResponse { Code = completed.Error?.Code ?? "completion_failed", Message = completed.Error?.Message ?? "Creation could not be completed." },
                    null,
                    this.State);
            }

            var character = completed.Character;
            var placement = PartyRules.PlaceNewCharacter(this.State.Party, character.Id, playerId, this.isSolo);
            var characters = new Dictionary<Guid, Character>(this.State.Characters)
            {
                [character.Id] = character,
            };
            this.State = this.State with
            {
                Party = placement.Party,
                Characters = characters,
            };
            if (this.saveManager is not null)
            {
                await this.saveManager.SaveAsync(this.State, cancellationToken);
            }

            this.drafts.Remove(playerId);
            return new CharacterCreationUpdate(
                true,
                false,
                null,
                null,
                BuildCreatedMessage(completed.Sheet),
                null,
                BuildPartyMessage(placement.Party, character.Id),
                this.State);
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Builds a non-mutating preview for the current draft or a candidate choice.
    /// </summary>
    /// <param name="playerId">Creating player id.</param>
    /// <param name="candidate">Optional candidate choice.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Preview response.</returns>
    public async Task<PreviewCreationResponse> PreviewAsync(Guid playerId, CreationChoice? candidate = null, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!this.drafts.TryGetValue(playerId, out var draft))
            {
                return new PreviewCreationResponse { Success = false, Code = "no_active_creation", Message = "No active character creation draft." };
            }

            var content = await this.contentLoader.LoadAsync(cancellationToken);
            var state = draft;
            if (candidate is not null)
            {
                var applied = CharacterCreationRules.ApplyChoice(draft, candidate, content, this.rng);
                if (!applied.Success)
                {
                    return new PreviewCreationResponse
                    {
                        Success = false,
                        Code = applied.Error?.Code ?? "invalid_selection",
                        Message = applied.Error?.Message ?? "Invalid creation choice.",
                    };
                }

                state = applied.State;
            }

            var preview = CharacterCreationRules.BuildPreview(state, content);
            return new PreviewCreationResponse { Success = true, Preview = CreationPreviewMapper.ToMessage(preview) };
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Rolls a server-side 4d6-drop-lowest ability score set for preview/reroll without changing the draft.
    /// </summary>
    /// <param name="playerId">Creating player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Roll response with rolled scores.</returns>
    public async Task<CreationRollScoresResponse> RollAbilityScoresAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!this.drafts.TryGetValue(playerId, out var draft))
            {
                return new CreationRollScoresResponse { Success = false, Code = "no_active_creation", Message = "No active character creation draft." };
            }

            if (draft.CurrentStep != CreationStep.AbilityScores)
            {
                return new CreationRollScoresResponse { Success = false, Code = "invalid_step", Message = "Ability score rolling is only available during ability score selection." };
            }

            var rolled = CharacterCreationRules.RollAbilityScores(this.rng);
            this.rng = rolled.Rng;
            return new CreationRollScoresResponse
            {
                Success = true,
                Scores = rolled.Scores.ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value),
            };
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Generates content-aware character name suggestions for the active draft.
    /// </summary>
    /// <param name="playerId">Creating player id.</param>
    /// <param name="count">Suggestion count.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Name suggestion response.</returns>
    public async Task<CreationNameSuggestionsResponse> SuggestNamesAsync(Guid playerId, int count = 6, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!this.drafts.TryGetValue(playerId, out var draft))
            {
                return new CreationNameSuggestionsResponse { Success = false, Code = "no_active_creation", Message = "No active character creation draft." };
            }

            var content = await this.contentLoader.LoadAsync(cancellationToken);
            var (seedValue, nextRng) = this.rng.NextInt(0, int.MaxValue);
            this.rng = nextRng;
            var names = CreationPreviewMapper.SuggestNames(draft, content, count, (ulong)(uint)seedValue);
            return new CreationNameSuggestionsResponse { Success = true, Names = names };
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Cancels and discards a player's draft.
    /// </summary>
    /// <param name="playerId">Creating player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Creation update with cancellation flag.</returns>
    public async Task<CharacterCreationUpdate> CancelAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        await this.gate.WaitAsync(cancellationToken);
        try
        {
            if (!this.drafts.Remove(playerId))
            {
                return this.ErrorResult("no_active_creation", "No active creation draft for this player.");
            }

            return new CharacterCreationUpdate(
                true,
                true,
                null,
                null,
                null,
                null,
                null,
                this.State) with
            {
                // Caller can build broadcast from Cancelled flag + player id.
            };
        }
        finally
        {
            this.gate.Release();
        }
    }

    /// <summary>
    /// Discards a player's draft when they disconnect (partial drafts are never persisted).
    /// </summary>
    /// <param name="playerId">Disconnecting player id.</param>
    public void Disconnect(Guid playerId)
    {
        this.drafts.Remove(playerId);
    }

    private static RngState CreateRandomRng()
    {
        var bytes = RandomNumberGenerator.GetBytes(sizeof(ulong));
        return RngState.Create(BitConverter.ToUInt64(bytes, 0));
    }

    private CharacterCreationUpdate ErrorResult(string code, string message)
        => new(false, false, null, null, null, new CreationErrorResponse { Code = code, Message = message }, null, this.State);

    private CreationStepResponse BuildStep(Guid playerId, CreationState state, GameContent content)
    {
        var options = CharacterCreationRules.GetStepOptions(state, content);
        return new CreationStepResponse
        {
            PlayerId = playerId,
            Step = (int)options.Step,
            StepNumber = options.StepNumber,
            StepName = options.StepName,
            Options = options.Options.Select(o => new CreationOptionMessage
            {
                Id = o.Id,
                Label = o.Label,
                Description = o.Description,
                Metadata = o.Metadata is null ? null : new Dictionary<string, string>(o.Metadata),
            }).ToArray(),
            CompletedSteps = options.CompletedSteps.Select(s => (int)s).ToArray(),
            IsComplete = state.IsReadyToComplete,
            Prompt = options.Prompt,
            MinSelections = options.MinSelections,
            MaxSelections = options.MaxSelections,
            Metadata = options.Metadata is null ? null : new Dictionary<string, string>(options.Metadata),
            Preview = CreationPreviewMapper.ToMessage(CharacterCreationRules.BuildPreview(state, content)),
        };
    }

    private static CharacterCreatedMessage BuildCreatedMessage(CharacterSheet sheet)
    {
        var abilities = new Dictionary<string, int>
        {
            [nameof(Ability.Strength)] = sheet.AbilityScores.Strength,
            [nameof(Ability.Dexterity)] = sheet.AbilityScores.Dexterity,
            [nameof(Ability.Constitution)] = sheet.AbilityScores.Constitution,
            [nameof(Ability.Intelligence)] = sheet.AbilityScores.Intelligence,
            [nameof(Ability.Wisdom)] = sheet.AbilityScores.Wisdom,
            [nameof(Ability.Charisma)] = sheet.AbilityScores.Charisma,
        };
        return new CharacterCreatedMessage
        {
            CharacterId = sheet.CharacterId,
            OwnerId = sheet.OwnerId,
            Name = sheet.Name,
            Level = sheet.Level,
            ClassId = sheet.ClassId,
            SpeciesId = sheet.SpeciesId,
            LineageId = sheet.LineageId,
            BackgroundId = sheet.BackgroundId,
            AbilityScores = abilities,
            HitDie = sheet.HitDie ?? 0,
            MaxHp = sheet.MaxHp,
            CurrentHp = sheet.CurrentHp,
            ProficiencyBonus = sheet.ProficiencyBonus,
            ArmorClass = sheet.ArmorClass ?? 10,
            Initiative = sheet.Initiative ?? 0,
            SpellSaveDC = sheet.SpellSaveDC,
            SpellAttackBonus = sheet.SpellAttackBonus,
            SpellSlots = sheet.SpellSlots is null ? null : new Dictionary<int, int>(sheet.SpellSlots),
            Cantrips = sheet.Cantrips?.ToArray(),
            PreparedSpells = sheet.PreparedSpells?.ToArray(),
            Spellbook = sheet.Spellbook?.ToArray(),
            EquipmentItemIds = sheet.EquipmentItemIds?.ToArray() ?? Array.Empty<string>(),
            CurrencyCopper = sheet.CurrencyCopper ?? 0,
            FeatureIds = sheet.FeatureIds?.ToArray() ?? Array.Empty<string>(),
            TraitIds = sheet.TraitIds?.ToArray() ?? Array.Empty<string>(),
            FeatIds = sheet.FeatIds.ToArray(),
        };
    }

    private static PartyUpdatedMessage BuildPartyMessage(Party party, Guid updatedCharacterId)
        => new()
        {
            ActiveCharacterIds = party.Active.Select(m => m.CharacterId).ToArray(),
            RosterCharacterIds = party.Roster.Select(m => m.CharacterId).ToArray(),
            UpdatedCharacterId = updatedCharacterId,
        };
}

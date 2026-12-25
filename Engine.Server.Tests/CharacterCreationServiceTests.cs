namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Xunit;

public sealed class CharacterCreationServiceTests
{
    private readonly string contentRoot;

    public CharacterCreationServiceTests()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        this.contentRoot = Path.Combine(directory!.FullName, "Content");
    }

    private static GameState InitialState(bool inCombat = false)
        => new(
            Guid.NewGuid(),
            Party.Empty,
            new Dictionary<Guid, Character>(),
            GameClock.Zero,
            RngState.Create(1),
            ActiveCombat: inCombat ? new CombatState(Guid.NewGuid()) : null);

    private CharacterCreationService CreateService(GameState? state = null, FakeSaveManager? save = null, bool isSolo = true)
        => new(new JsonContentLoader(this.contentRoot), state ?? InitialState(), save, isSolo, RngState.Create(42));

    private static async Task<CharacterCreationUpdate> SubmitFighterAsync(CharacterCreationService service, Guid playerId, string name = "Aria")
    {
        await service.StartCreationAsync(playerId);
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"));
        await service.SubmitChoiceAsync(
            playerId,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: new Dictionary<Ability, int>
                {
                    [Ability.Strength] = 15,
                    [Ability.Dexterity] = 14,
                    [Ability.Constitution] = 13,
                    [Ability.Intelligence] = 12,
                    [Ability.Wisdom] = 10,
                    [Ability.Charisma] = 8,
                },
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }));
        await service.SubmitChoiceAsync(
            playerId,
            new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SetName, Id: name, SecondaryId: "LawfulGood"));
        return await service.FinalizeAsync(playerId);
    }

    [Fact]
    public async Task FullCreation_ExplicitReviewFinalizeSavesImmediatelyAndPlacesInActiveParty()
    {
        var playerId = Guid.NewGuid();
        var save = new FakeSaveManager();
        var service = this.CreateService(save: save);
        await service.StartCreationAsync(playerId);
        Assert.True(service.HasDraft(playerId));
        var invalid = await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "not-a-class"));
        Assert.False(invalid.Success);
        Assert.Equal("unknown_option", invalid.Error!.Code);
        Assert.True(service.HasDraft(playerId));

        var update = await SubmitFighterAsync(service, playerId);
        Assert.True(update.Success, update.Error?.Message);
        Assert.NotNull(update.Created);
        Assert.NotNull(update.Party);
        Assert.Equal("Aria", update.Created!.Name);
        Assert.Equal(12, update.Created.MaxHp);
        Assert.Equal(17, update.Created.ArmorClass);
        Assert.Equal(1, update.Created.Level);
        Assert.Contains("chain-mail", update.Created.EquipmentItemIds);
        Assert.Equal(1, save.SaveCount);
        Assert.Single(service.State.Characters);
        Assert.Contains(update.Created.CharacterId, update.Party!.ActiveCharacterIds);
        Assert.Contains(update.Created.CharacterId, update.Party.RosterCharacterIds);
        Assert.False(service.HasDraft(playerId));
        Assert.Equal(0, service.DraftCount);
    }

    [Fact]
    public async Task MultiplayerPlacement_AllowsOneActiveCharacterPerPlayerAndOthersInRoster()
    {
        var playerOne = Guid.NewGuid();
        var playerTwo = Guid.NewGuid();
        var service = this.CreateService(isSolo: false);

        var first = await SubmitFighterAsync(service, playerOne, "First");
        Assert.Contains(first.Created!.CharacterId, first.Party!.ActiveCharacterIds);

        var second = await SubmitFighterAsync(service, playerOne, "Second");
        Assert.DoesNotContain(second.Created!.CharacterId, second.Party!.ActiveCharacterIds);
        Assert.Contains(second.Created.CharacterId, second.Party.RosterCharacterIds);

        var otherPlayer = await SubmitFighterAsync(service, playerTwo, "Third");
        Assert.Contains(otherPlayer.Created!.CharacterId, otherPlayer.Party!.ActiveCharacterIds);
        Assert.Equal(2, otherPlayer.Party.ActiveCharacterIds.Length);
        Assert.Equal(3, otherPlayer.Party.RosterCharacterIds.Length);
    }

    [Fact]
    public async Task Creation_IsBlockedInCombatAndDraftsDropOnCancelOrDisconnect()
    {
        var playerId = Guid.NewGuid();
        var combatService = this.CreateService(InitialState(inCombat: true));
        var blocked = await combatService.StartCreationAsync(playerId);
        Assert.False(blocked.Success);
        Assert.Equal("combat_active", blocked.Error!.Code);

        var service = this.CreateService();
        await service.StartCreationAsync(playerId);
        var cancelled = await service.CancelAsync(playerId);
        Assert.True(cancelled.Success);
        Assert.True(cancelled.Cancelled);
        Assert.False(service.HasDraft(playerId));

        await service.StartCreationAsync(playerId);
        service.Disconnect(playerId);
        Assert.False(service.HasDraft(playerId));
        var afterDisconnect = await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SetName, Id: "Ghost"));
        Assert.False(afterDisconnect.Success);
        Assert.Equal("no_active_creation", afterDisconnect.Error!.Code);
    }

    [Fact]
    public async Task MultiplePlayers_CanCreateConcurrentlyWithoutBlockingEachOther()
    {
        var service = this.CreateService();
        var players = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();
        await Task.WhenAll(players.Select(p => service.StartCreationAsync(p)));
        Assert.Equal(3, service.DraftCount);
        await Task.WhenAll(players.Select(p => service.SubmitChoiceAsync(p, new CreationChoice(CreationChoiceKind.SetName, Id: $"Player-{p:N}"))));
        await Task.WhenAll(players.Select(p => service.SubmitChoiceAsync(p, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"))));
        Assert.All(players, player => Assert.True(service.HasDraft(player)));

        var steps = players.Select(async player =>
        {
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"));
            await service.SubmitChoiceAsync(player, new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: new Dictionary<Ability, int>
                {
                    [Ability.Strength] = 15,
                    [Ability.Dexterity] = 14,
                    [Ability.Constitution] = 13,
                    [Ability.Intelligence] = 12,
                    [Ability.Wisdom] = 10,
                    [Ability.Charisma] = 8,
                },
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }));
            await service.SubmitChoiceAsync(player, new CreationChoice(CreationChoiceKind.SetName, Id: $"Player-{player:N}", SecondaryId: "Neutral"));
            return await service.FinalizeAsync(player);
        }).ToArray();
        var results = await Task.WhenAll(steps);
        Assert.All(results, r => Assert.True(r.Success, r.Error?.Message));
        Assert.Equal(3, service.State.Characters.Count);
        Assert.Equal(0, service.DraftCount);
    }

    [Fact]
    public async Task GuidedCreation_PreviewRollsSuggestionsReviewAndFinalize()
    {
        var playerId = Guid.NewGuid();
        var service = this.CreateService();
        await service.StartCreationAsync(playerId);
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"));
        var speciesStep = await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"));
        Assert.True(speciesStep.Success, speciesStep.Error?.Message);
        Assert.Equal("AbilityScores", speciesStep.Step!.StepName);
        Assert.NotNull(speciesStep.Step.Preview);
        Assert.False(speciesStep.Step.Preview!.HasAbilityScores);

        var suggestions = await service.SuggestNamesAsync(playerId);
        Assert.True(suggestions.Success);
        Assert.Equal(6, suggestions.Names.Length);
        Assert.Equal(6, suggestions.Names.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var rollA = await service.RollAbilityScoresAsync(playerId);
        var rollB = await service.RollAbilityScoresAsync(playerId);
        Assert.True(rollA.Success);
        Assert.True(rollB.Success);
        Assert.Equal(6, rollA.Scores.Count);
        Assert.NotEqual(
            string.Join(",", rollA.Scores.OrderBy(kvp => kvp.Key).Select(kvp => kvp.Value)),
            string.Join(",", rollB.Scores.OrderBy(kvp => kvp.Key).Select(kvp => kvp.Value)));
        Assert.True(service.HasDraft(playerId));
        var currentPreview = await service.PreviewAsync(playerId);
        Assert.True(currentPreview.Success);
        Assert.False(currentPreview.Preview!.HasAbilityScores);

        var rolledCandidate = new CreationChoice(
            CreationChoiceKind.SetAbilityScores,
            AbilityScoreMethod: AbilityScoreMethod.Rolled4d6,
            AbilityScores: rollB.Scores.ToDictionary(kvp => Enum.Parse<Ability>(kvp.Key), kvp => kvp.Value),
            BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 });
        var preview = await service.PreviewAsync(playerId, rolledCandidate);
        Assert.True(preview.Success);
        Assert.NotNull(preview.Preview);
        Assert.True(preview.Preview!.HasAbilityScores);
        Assert.NotNull(preview.Preview.MaxHp);

        var premature = await service.FinalizeAsync(playerId);
        Assert.False(premature.Success);
        Assert.Equal("review_required", premature.Error!.Code);

        await service.SubmitChoiceAsync(playerId, rolledCandidate);
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }));
        await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }));
        var review = await service.SubmitChoiceAsync(playerId, new CreationChoice(CreationChoiceKind.SetName, Id: "Rowan", SecondaryId: "Neutral"));
        Assert.True(review.Success, review.Error?.Message);
        Assert.Null(review.Created);
        Assert.Equal("Review", review.Step!.StepName);
        Assert.True(review.Step.IsComplete);
        Assert.True(review.Step.Preview!.IsComplete);
        Assert.Equal("Rowan", review.Step.Preview.Name);
        Assert.NotEmpty(review.Step.Preview.WeaponAttacks);
        Assert.Empty(service.State.Characters);

        var finalized = await service.FinalizeAsync(playerId);
        Assert.True(finalized.Success, finalized.Error?.Message);
        Assert.NotNull(finalized.Created);
        Assert.Equal("Rowan", finalized.Created!.Name);
        Assert.False(service.HasDraft(playerId));
    }

    private sealed class FakeSaveManager : ISaveManager
    {
        public int SaveCount { get; private set; }

        public GameState? LastState { get; private set; }

        public Task SaveAsync(GameState state, CancellationToken cancellationToken = default)
        {
            this.SaveCount++;
            this.LastState = state;
            return Task.CompletedTask;
        }
    }
}

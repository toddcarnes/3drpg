namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class DeathSaveAndRecoveryTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task SoloPcAtZeroHp_ContinuesCombatForDeathSavesUntilRecoverStableOrDead()
    {
        var content = await this.LoadContentAsync();
        var ownerId = Guid.NewGuid();
        var pc = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Name = "SoloHero",
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = new AbilityScores(16, 14, 14, 10, 12, 8),
            Progression = ProgressionInputs.LevelOne("fighter"),
            CurrentHp = 0,
            MaxHp = 12,
            ActiveEffects = new[]
            {
                new ActiveEffect { Id = "unconscious", SourceId = "combat", ConditionId = "unconscious" },
            },
        };

        var state = new GameState(
            Guid.NewGuid(),
            new Party(new[] { new PartyMember(pc.Id, ownerId) }, new[] { new PartyMember(pc.Id, ownerId) }),
            new Dictionary<Guid, Character> { [pc.Id] = pc },
            GameClock.Zero,
            RngState.Create(42),
            Timestamp: DateTime.UtcNow);

        var start = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0)) });
        Assert.True(start.Success, start.Error);
        // Solo PC at 0 HP (not yet stable/dead) must keep combat active so Death Saves resolve.
        Assert.NotEqual(CombatPhase.Ended, start.Combat.Phase);

        var combat = start.Combat;
        var rng = start.Rng;
        var sawDeathSave = false;
        for (var i = 0; i < 12 && combat.Phase != CombatPhase.Ended; i++)
        {
            var actorId = combat.CurrentActorId;
            if (actorId is null)
            {
                break;
            }

            var step = CombatRules.Apply(
                combat,
                new CombatAction(CombatActionKind.EndTurn, actorId.Value),
                new CombatContext(content),
                rng);
            Assert.True(step.Success, step.Error);
            if (step.Events is not null && step.Events.Any(e => e.Kind == "death_save"))
            {
                sawDeathSave = true;
            }

            combat = step.State;
            rng = step.Rng;

            if (combat.Combatants[pc.Id].Hp > 0)
            {
                break;
            }
        }

        Assert.True(sawDeathSave);
        var finalPc = combat.Combatants[pc.Id];
        Assert.True(finalPc.Hp > 0 || finalPc.IsStable || finalPc.IsDead);
        if (finalPc.IsDead)
        {
            Assert.True(finalPc.Character!.IsDead);
            Assert.Equal(CombatPhase.Ended, combat.Phase);
        }
        else if (finalPc.IsStable)
        {
            Assert.False(finalPc.Character!.IsDead);
            Assert.Equal(CombatPhase.Ended, combat.Phase);
        }
    }

    [Fact]
    public void RecoverFromStable_AdvancesClock1d4HoursAndRestoresOneHp()
    {
        var ownerId = Guid.NewGuid();
        var pc = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Name = "StableHero",
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = new AbilityScores(16, 14, 14, 10, 12, 8),
            Progression = ProgressionInputs.LevelOne("fighter"),
            CurrentHp = 0,
            MaxHp = 12,
            IsDead = false,
            ActiveEffects = new[]
            {
                new ActiveEffect { Id = "unconscious", SourceId = "combat", ConditionId = "unconscious" },
                new ActiveEffect { Id = "prone", SourceId = "combat", ConditionId = "prone" },
            },
        };

        var state = new GameState(
            Guid.NewGuid(),
            new Party(new[] { new PartyMember(pc.Id, ownerId) }, new[] { new PartyMember(pc.Id, ownerId) }),
            new Dictionary<Guid, Character> { [pc.Id] = pc },
            GameClock.Zero,
            RngState.Create(17),
            Timestamp: DateTime.UtcNow);

        var recovered = ExplorationRules.RecoverFromStable(state, pc.Id);
        Assert.True(recovered.Success, recovered.Error);
        var updatedPc = recovered.State.Characters[pc.Id];
        Assert.Equal(1, updatedPc.CurrentHp);
        Assert.Empty(updatedPc.ActiveEffects);
        var elapsedHours = recovered.State.Clock.Elapsed.TotalHours;
        Assert.InRange(elapsedHours, 1, 4);

        // Dead character cannot recover naturally
        var deadState = state with
        {
            Characters = new Dictionary<Guid, Character> { [pc.Id] = pc with { IsDead = true } },
        };
        var deadAttempt = ExplorationRules.RecoverFromStable(deadState, pc.Id);
        Assert.False(deadAttempt.Success);
        Assert.Contains("dead", deadAttempt.Error!, StringComparison.OrdinalIgnoreCase);
    }
}

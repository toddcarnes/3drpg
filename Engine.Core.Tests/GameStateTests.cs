namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class GameStateTests
{
    private readonly TestCharacterFixture fixture = new();

    [Fact]
    public void GameState_HoldsPartyCharactersClockRngAndOptionalSeams()
    {
        var character = this.fixture.CreateLevelOne("fighter");
        var placement = PartyRules.PlaceNewCharacter(Party.Empty, character.Id, character.OwnerId, true);
        var state = new GameState(
            Guid.NewGuid(),
            placement.Party,
            new Dictionary<Guid, Character> { [character.Id] = character },
            GameClock.Zero.AdvanceSeconds(60),
            RngState.Create(123),
            CurrentSceneId: "entrance",
            ActiveCombat: new CombatState(Guid.NewGuid()),
            WorldState: new WorldState());

        var sheet = state.GetCharacterSheet(character.Id);

        Assert.Equal(character.Id, sheet.CharacterId);
        Assert.Equal(60, state.Clock.ElapsedSeconds);
        Assert.Equal(123UL, state.Rng.Seed);
        Assert.Equal("entrance", state.CurrentSceneId);
        Assert.NotNull(state.ActiveCombat);
        Assert.Equal(1, state.ActiveCombat!.Round);
        Assert.NotNull(state.WorldState);
    }

    [Fact]
    public void GameState_GetCharacterSheet_MissingCharacter_Throws()
    {
        var state = new GameState(
            Guid.NewGuid(),
            Party.Empty,
            new Dictionary<Guid, Character>(),
            GameClock.Zero,
            RngState.Create(1));

        Assert.Throws<KeyNotFoundException>(() => state.GetCharacterSheet(Guid.NewGuid()));
    }
}

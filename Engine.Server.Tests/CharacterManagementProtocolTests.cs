namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class CharacterManagementProtocolTests
{
    private static T RoundTrip<T>(T message)
    {
        var bytes = MessagePackSerializer.Serialize(message);
        var result = MessagePackSerializer.Deserialize<T>(bytes);
        Assert.NotNull(result);
        var bytesAgain = MessagePackSerializer.Serialize(result);
        Assert.Equal(bytes, bytesAgain);
        return result;
    }

    [Fact]
    public void ManagementRequests_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var characterId = Guid.NewGuid();
        var prepare = RoundTrip(new PrepareSpellsRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            CharacterId = characterId,
            PreparedSpellIds = new[] { "alarm", "burning-hands" },
        });
        Assert.Equal(playerId, prepare.PlayerId);
        Assert.Equal(gameId, prepare.GameId);
        Assert.Equal(characterId, prepare.CharacterId);
        Assert.Equal(new[] { "alarm", "burning-hands" }, prepare.PreparedSpellIds);

        var attune = RoundTrip(new AttuneInventoryItemRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            CharacterId = characterId,
            EntryId = "ring-of-protection#1",
        });
        Assert.Equal("ring-of-protection#1", attune.EntryId);
        Assert.Equal(characterId, attune.CharacterId);

        var end = RoundTrip(new EndAttunementInventoryItemRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            EntryId = "ring-of-protection#1",
        });
        Assert.Equal("ring-of-protection#1", end.EntryId);

        var drop = RoundTrip(new DropInventoryItemRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            EntryId = "potion-of-healing#1",
            Quantity = 2,
        });
        Assert.Equal(2, drop.Quantity);
        Assert.Equal("potion-of-healing#1", drop.EntryId);

        var choice = new RestCharacterChoiceMessage
        {
            CharacterId = Guid.NewGuid(),
            HitDiceToSpend = 1,
            SwapOutWeaponMasteryId = "flail",
            SwapInWeaponMasteryId = "longsword",
            PreparedSpellIds = new[] { "alarm" },
        };
        var rest = RoundTrip(new ExplorationRestRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            RestKind = 1,
            CharacterChoices = new[] { choice },
        });
        Assert.Single(rest.CharacterChoices!);
        Assert.Equal(choice.CharacterId, rest.CharacterChoices![0].CharacterId);
        Assert.Equal(1, rest.CharacterChoices[0].HitDiceToSpend);
        Assert.Equal("flail", rest.CharacterChoices[0].SwapOutWeaponMasteryId);
        Assert.Equal("longsword", rest.CharacterChoices[0].SwapInWeaponMasteryId);
        Assert.Equal(new[] { "alarm" }, rest.CharacterChoices[0].PreparedSpellIds);
    }

    [Fact]
    public void ManagementResponseAndStatusSurfaces_RoundTrip()
    {
        var effect = new GameActiveEffectMessage
        {
            Id = "prone",
            Name = "Prone",
            ConditionId = "prone",
            Description = "Prone condition",
            DurationType = 1,
            DurationValue = 2,
            DurationBoundary = 1,
            DurationText = "2 rounds",
            RequiresConcentration = false,
            SourceName = "Environment",
        };
        var detail = new GameCharacterDetailResponse
        {
            CharacterId = Guid.NewGuid(),
            Name = "Elara",
            Exhaustion = 2,
            IsDead = false,
            ConcentrationSpellId = "detect-magic",
            ConcentrationSpellName = "Detect Magic",
            ConcentrationDurationText = "10 minutes",
            ActiveEffects = new[] { effect },
            CanPrepareSpells = true,
            PreparedSpellLimit = 4,
            PrepareSpellCandidates = new[]
            {
                new GameSpellOptionMessage { SpellId = "alarm", Name = "Alarm", IsPrepared = true },
                new GameSpellOptionMessage { SpellId = "color-spray", Name = "Color Spray", IsPrepared = false },
            },
            AttunedCount = 1,
            MaxAttuned = 3,
            Inventory = new[]
            {
                new GameInventoryEntryMessage
                {
                    EntryId = "ring-of-protection#1",
                    ItemId = "ring-of-protection",
                    Name = "Ring of Protection",
                    RequiresAttunement = true,
                    AttunementPrerequisite = "a Spellcaster",
                    IsCursed = false,
                    Attuned = true,
                },
            },
        };
        var snapshot = new GameSnapshotResponse
        {
            GameId = Guid.NewGuid(),
            ActiveParty = new[]
            {
                new GamePartyMemberSnapshotMessage
                {
                    CharacterId = detail.CharacterId,
                    ActiveEffects = new[] { effect },
                    Exhaustion = 2,
                    ConcentrationSpellId = "detect-magic",
                    ConcentrationSpellName = "Detect Magic",
                    TemporaryHp = 5,
                },
            },
            Combat = new GameCombatSnapshotMessage
            {
                Combatants = new[]
                {
                    new GameCombatantSnapshotMessage
                    {
                        Id = detail.CharacterId,
                        ActiveEffects = new[] { effect },
                        Exhaustion = 1,
                        ConcentrationSpellId = "detect-magic",
                        ConcentrationSpellName = "Detect Magic",
                        TemporaryHp = 4,
                        IsStable = true,
                        IsDisengaged = true,
                        HasHelpAdvantage = true,
                        DeathSaveSuccesses = 1,
                        DeathSaveFailures = 2,
                    },
                },
            },
        };
        var response = RoundTrip(new GameCharacterManagementResponse
        {
            Success = true,
            Message = "Attuned.",
            Detail = detail,
            Snapshot = snapshot,
        });
        Assert.True(response.Success);
        Assert.Equal("Attuned.", response.Message);
        Assert.Equal(2, response.Detail.Exhaustion);
        Assert.Equal("Detect Magic", response.Detail.ConcentrationSpellName);
        Assert.Equal("10 minutes", response.Detail.ConcentrationDurationText);
        Assert.True(response.Detail.CanPrepareSpells);
        Assert.Equal(4, response.Detail.PreparedSpellLimit);
        Assert.Equal(2, response.Detail.PrepareSpellCandidates.Length);
        Assert.True(response.Detail.PrepareSpellCandidates[0].IsPrepared);
        Assert.Equal(1, response.Detail.AttunedCount);
        Assert.Equal(3, response.Detail.MaxAttuned);
        Assert.True(response.Detail.Inventory[0].RequiresAttunement);
        Assert.Equal("a Spellcaster", response.Detail.Inventory[0].AttunementPrerequisite);
        Assert.Equal("2 rounds", response.Detail.ActiveEffects[0].DurationText);
        Assert.Equal("Environment", response.Detail.ActiveEffects[0].SourceName);
        var party = Assert.Single(response.Snapshot.ActiveParty);
        Assert.Equal(2, party.Exhaustion);
        Assert.Equal(5, party.TemporaryHp);
        Assert.Equal("Detect Magic", party.ConcentrationSpellName);
        Assert.Equal("Prone", party.ActiveEffects[0].Name);
        var combatant = Assert.Single(response.Snapshot.Combat!.Combatants);
        Assert.Equal(1, combatant.Exhaustion);
        Assert.Equal(4, combatant.TemporaryHp);
        Assert.True(combatant.IsStable);
        Assert.True(combatant.IsDisengaged);
        Assert.True(combatant.HasHelpAdvantage);
        Assert.Equal(1, combatant.DeathSaveSuccesses);
        Assert.Equal(2, combatant.DeathSaveFailures);
    }
}

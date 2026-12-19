namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class ProtocolRoundTripTests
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
    public void CreationStartAndCancelRequests_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        Assert.Equal(playerId, RoundTrip(new CreationStartRequest { PlayerId = playerId }).PlayerId);
        Assert.Equal(playerId, RoundTrip(new CreationCancelRequest { PlayerId = playerId }).PlayerId);
    }

    [Fact]
    public void CreationChoiceRequest_RoundTripsAllFields()
    {
        var playerId = Guid.NewGuid();
        var message = new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 5,
            Id = "fighter",
            Ids = new[] { "athletics", "perception" },
            SecondaryId = "elf-highelf",
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 15, ["Dexterity"] = 14 },
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
            ClassEquipmentOptionId = "a",
            BackgroundEquipmentOptionId = "b",
            Cantrips = new[] { "fire-bolt" },
            PreparedSpells = new[] { "magic-missile" },
            Spellbook = new[] { "magic-missile", "shield" },
            Invocations = new[] { "invocation-1" },
            CharacterName = "Aria",
            TargetStep = 2,
        };

        var result = RoundTrip(message);
        Assert.Equal(playerId, result.PlayerId);
        Assert.Equal(5, result.Kind);
        Assert.Equal("fighter", result.Id);
        Assert.Equal(new[] { "athletics", "perception" }, result.Ids);
        Assert.Equal("elf-highelf", result.SecondaryId);
        Assert.Equal(0, result.AbilityScoreMethod);
        Assert.Equal(15, result.AbilityScores!["Strength"]);
        Assert.Equal(2, result.BackgroundIncreases!["Strength"]);
        Assert.Equal("a", result.ClassEquipmentOptionId);
        Assert.Equal("b", result.BackgroundEquipmentOptionId);
        Assert.Equal("fire-bolt", result.Cantrips![0]);
        Assert.Equal("magic-missile", result.PreparedSpells![0]);
        Assert.Equal("shield", result.Spellbook![1]);
        Assert.Equal("invocation-1", result.Invocations![0]);
        Assert.Equal("Aria", result.CharacterName);
        Assert.Equal(2, result.TargetStep);
    }

    [Fact]
    public void CreationStepResponseAndOptions_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var message = new CreationStepResponse
        {
            PlayerId = playerId,
            Step = 0,
            StepNumber = 1,
            StepName = "Class",
            Options = new[]
            {
                new CreationOptionMessage
                {
                    Id = "fighter",
                    Label = "Fighter",
                    Description = "Martial class",
                    Metadata = new Dictionary<string, string> { ["hitDie"] = "10" },
                },
            },
            CompletedSteps = new[] { 0, 1 },
            IsComplete = false,
            Prompt = "Choose a class.",
            MinSelections = 1,
            MaxSelections = 1,
            Metadata = new Dictionary<string, string> { ["source"] = "test" },
        };

        var result = RoundTrip(message);
        Assert.Equal(playerId, result.PlayerId);
        Assert.Equal(1, result.StepNumber);
        Assert.Equal("Class", result.StepName);
        Assert.Equal("fighter", result.Options[0].Id);
        Assert.Equal("10", result.Options[0].Metadata!["hitDie"]);
        Assert.Equal(new[] { 0, 1 }, result.CompletedSteps);
        Assert.Equal("Choose a class.", result.Prompt);
        Assert.Equal(1, result.MinSelections);
        Assert.Equal(1, result.MaxSelections);
        Assert.Equal("test", result.Metadata!["source"]);
    }

    [Fact]
    public void ConfirmationErrorCancelledAndPartyMessages_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var confirmation = RoundTrip(new CreationSelectionConfirmed
        {
            PlayerId = playerId,
            Step = 1,
            StepNumber = 2,
            StepName = "Species",
            Advanced = true,
            IsComplete = false,
        });
        Assert.Equal("Species", confirmation.StepName);
        Assert.True(confirmation.Advanced);

        var error = RoundTrip(new CreationErrorResponse { Code = "invalid_step", Message = "Wrong step." });
        Assert.Equal("invalid_step", error.Code);
        Assert.Equal("Wrong step.", error.Message);

        var cancelled = RoundTrip(new CreationCancelledMessage { PlayerId = playerId });
        Assert.Equal(playerId, cancelled.PlayerId);

        var characterId = Guid.NewGuid();
        var party = RoundTrip(new PartyUpdatedMessage
        {
            ActiveCharacterIds = new[] { characterId },
            RosterCharacterIds = new[] { characterId, Guid.NewGuid() },
            UpdatedCharacterId = characterId,
        });
        Assert.Equal(characterId, party.ActiveCharacterIds[0]);
        Assert.Equal(2, party.RosterCharacterIds.Length);
        Assert.Equal(characterId, party.UpdatedCharacterId);
    }

    [Fact]
    public void CharacterCreatedMessage_RoundTripsFullSheet()
    {
        var characterId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var message = new CharacterCreatedMessage
        {
            CharacterId = characterId,
            OwnerId = ownerId,
            Name = "Elara",
            Level = 1,
            ClassId = "wizard",
            SpeciesId = "elf",
            LineageId = "elf-highelf",
            BackgroundId = "sage",
            AbilityScores = new Dictionary<string, int> { ["Intelligence"] = 17, ["Constitution"] = 14 },
            HitDie = 6,
            MaxHp = 8,
            CurrentHp = 8,
            ProficiencyBonus = 2,
            ArmorClass = 12,
            Initiative = 2,
            SpellSaveDC = 13,
            SpellAttackBonus = 5,
            SpellSlots = new Dictionary<int, int> { [1] = 2 },
            Cantrips = new[] { "fire-bolt", "light", "prestidigitation" },
            PreparedSpells = new[] { "magic-missile" },
            Spellbook = new[] { "magic-missile", "shield" },
            EquipmentItemIds = new[] { "dagger", "spellbook" },
            CurrencyCopper = 1000,
            FeatureIds = new[] { "spellcasting-1" },
            TraitIds = new[] { "keen-senses" },
            FeatIds = new[] { "magic-initiate" },
        };

        var result = RoundTrip(message);
        Assert.Equal(characterId, result.CharacterId);
        Assert.Equal(ownerId, result.OwnerId);
        Assert.Equal("Elara", result.Name);
        Assert.Equal("elf-highelf", result.LineageId);
        Assert.Equal(17, result.AbilityScores["Intelligence"]);
        Assert.Equal(2, result.SpellSlots![1]);
        Assert.Equal("fire-bolt", result.Cantrips![0]);
        Assert.Equal(1000, result.CurrencyCopper);
        Assert.Equal("magic-initiate", result.FeatIds[0]);
    }

    [Fact]
    public void Messages_TolerateUnknownFields()
    {
        var playerId = Guid.NewGuid();
        var bytes = MessagePackSerializer.Serialize(new CreationStartRequestWithExtra
        {
            PlayerId = playerId,
            Extra = "future-field",
        });

        var message = MessagePackSerializer.Deserialize<CreationStartRequest>(bytes);
        Assert.NotNull(message);
        Assert.Equal(playerId, message!.PlayerId);
    }
}

[MessagePackObject]
public sealed class CreationStartRequestWithExtra
{
    [Key(0)]
    public Guid PlayerId { get; set; }

    [Key(1)]
    public string? Extra { get; set; }
}

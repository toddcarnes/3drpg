namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class LevelUpProtocolTests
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
    public void LevelUpSelectionAndRequests_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var selection = new LevelUpSelectionMessage
        {
            HitPointGainMode = 1,
            SubclassId = "champion",
            AbilityScoreIncreases = new Dictionary<string, int> { ["Constitution"] = 2 },
            FeatId = "grappler",
            FeatAbilityIncrease = "Strength",
            FeatureChoices = new Dictionary<string, string[]> { ["class:wizard:scholar-2"] = new[] { "arcana" } },
            CantripChoices = new[] { "acid-splash" },
            PreparedSpellChoices = new[] { "alarm" },
            SpellbookChoices = new[] { "burning-hands", "charm-person" },
            InvocationChoices = new[] { "pact-of-the-tome" },
        };

        var optionsRequest = RoundTrip(new GetLevelUpOptionsRequest { PlayerId = playerId, GameId = gameId });
        Assert.Equal(playerId, optionsRequest.PlayerId);
        Assert.Equal(gameId, optionsRequest.GameId);

        var previewRequest = RoundTrip(new PreviewLevelUpRequest { PlayerId = playerId, GameId = gameId, Selection = selection });
        Assert.Equal(1, previewRequest.Selection.HitPointGainMode);
        Assert.Equal("champion", previewRequest.Selection.SubclassId);
        Assert.Equal(2, previewRequest.Selection.AbilityScoreIncreases!["Constitution"]);
        Assert.Equal("grappler", previewRequest.Selection.FeatId);
        Assert.Equal("Strength", previewRequest.Selection.FeatAbilityIncrease);
        Assert.Equal(new[] { "arcana" }, previewRequest.Selection.FeatureChoices!["class:wizard:scholar-2"]);
        Assert.Equal(new[] { "acid-splash" }, previewRequest.Selection.CantripChoices);
        Assert.Equal(new[] { "alarm" }, previewRequest.Selection.PreparedSpellChoices);
        Assert.Equal(new[] { "burning-hands", "charm-person" }, previewRequest.Selection.SpellbookChoices);
        Assert.Equal(new[] { "pact-of-the-tome" }, previewRequest.Selection.InvocationChoices);

        var commit = RoundTrip(new LevelUpCharacterRequest { PlayerId = playerId, GameId = gameId, Selection = selection });
        Assert.Equal(playerId, commit.PlayerId);
        Assert.Equal(gameId, commit.GameId);
        Assert.Equal("champion", commit.Selection.SubclassId);
    }

    [Fact]
    public void LevelUpOptionsAndPreviewMessages_RoundTrip()
    {
        var options = RoundTrip(new LevelUpOptionsResponse
        {
            CharacterId = Guid.NewGuid(),
            CharacterName = "Aria",
            ClassId = "wizard",
            ClassName = "Wizard",
            CurrentLevel = 1,
            NextLevel = 2,
            PendingLevelUps = 1,
            HitDie = 6,
            ConstitutionModifier = 1,
            FixedAverageHpGain = 5,
            MinRolledHpGain = 2,
            MaxRolledHpGain = 7,
            AbilityOptions = new[]
            {
                new LevelUpAbilityOptionMessage { Ability = "Intelligence", CurrentScore = 15, Cap = 20 },
            },
            PendingGroups = new[]
            {
                new LevelUpChoiceGroupMessage
                {
                    Key = "class:wizard:scholar-2",
                    Kind = (int)LevelUpChoiceKind.FeatureChoice,
                    Title = "Scholar",
                    Prompt = "Choose one proficient skill to gain Expertise.",
                    MinPicks = 1,
                    MaxPicks = 1,
                    Options = new[]
                    {
                        new LevelUpChoiceOptionMessage
                        {
                            Id = "arcana",
                            Label = "Arcana",
                            Description = "Arcana skill.",
                            Metadata = new Dictionary<string, string> { ["ability"] = "Intelligence" },
                        },
                    },
                },
            },
            SkippedChoiceNotes = new[] { "Metamagic: spell choice options are not structured yet; skipped." },
        });
        Assert.Equal("Aria", options.CharacterName);
        Assert.Equal((int)LevelUpChoiceKind.FeatureChoice, options.PendingGroups[0].Kind);
        Assert.Equal("Intelligence", options.AbilityOptions[0].Ability);
        Assert.Equal("Intelligence", options.PendingGroups[0].Options[0].Metadata!["ability"]);
        Assert.Single(options.SkippedChoiceNotes);

        var preview = RoundTrip(new LevelUpPreviewResponse
        {
            CanCommit = false,
            PendingGroups = options.PendingGroups,
            Errors = new[]
            {
                new LevelUpValidationErrorMessage { Code = "invalid_feature_choice", Message = "Invalid option.", GroupKey = "class:wizard:scholar-2" },
            },
            Preview = new LevelUpPreviewMessage
            {
                MaxHpBefore = 8,
                MaxHpAfterMin = 13,
                MaxHpAfterMax = 13,
                HpGainMin = 5,
                HpGainMax = 5,
                RolledHp = false,
                AbilityScoresBefore = new Dictionary<string, int> { ["Intelligence"] = 15 },
                AbilityScoresAfter = new Dictionary<string, int> { ["Intelligence"] = 15 },
                SubclassId = null,
                SubclassName = null,
                FeatId = null,
                FeatName = null,
                FeatAbilityIncrease = null,
                NewFeatureNames = new[] { "Scholar" },
                ChosenFeatures = new[]
                {
                    new LevelUpChosenFeatureMessage
                    {
                        GroupKey = "class:wizard:scholar-2",
                        FeatureName = "Scholar",
                        OptionId = "arcana",
                        OptionLabel = "Arcana",
                        GrantsExpertise = true,
                    },
                },
                NewCantripNames = new[] { "Light" },
                NewPreparedSpellNames = new[] { "Shield" },
                NewSpellbookSpellNames = new[] { "Magic Missile", "Sleep" },
                NewInvocationNames = Array.Empty<string>(),
                SpellSlotsBefore = new Dictionary<int, int> { [1] = 1 },
                SpellSlotsAfter = new Dictionary<int, int> { [1] = 2 },
                MaxSpellSlotsBefore = new Dictionary<int, int> { [1] = 2 },
                MaxSpellSlotsAfter = new Dictionary<int, int> { [1] = 3 },
            },
            SkippedChoiceNotes = new[] { "Metamagic: skipped." },
        });
        Assert.False(preview.CanCommit);
        Assert.Equal("invalid_feature_choice", preview.Errors[0].Code);
        Assert.Equal("class:wizard:scholar-2", preview.Errors[0].GroupKey);
        Assert.True(preview.Preview.ChosenFeatures[0].GrantsExpertise);
        Assert.Equal(2, preview.Preview.SpellSlotsAfter[1]);
        Assert.Equal(3, preview.Preview.MaxSpellSlotsAfter[1]);
        Assert.Equal("Magic Missile", preview.Preview.NewSpellbookSpellNames[0]);
    }
}

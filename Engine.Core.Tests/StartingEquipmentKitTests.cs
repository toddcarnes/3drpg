namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>Verifies starter kits expand into accessible inventory items (#109).</summary>
public sealed class StartingEquipmentKitTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    private static CreationState Apply(CreationState state, CreationChoice choice, GameContent content)
    {
        var result = CharacterCreationRules.ApplyChoice(state, choice, content, RngState.Create(7));
        Assert.True(result.Success, $"{choice.Kind} failed: {result.Error?.Code} {result.Error?.Message}");
        return result.State;
    }

    [Fact]
    public async Task RogueBurglarsPack_ExpandsIntoIndividualAccessibleInventoryItems()
    {
        var content = await this.LoadContentAsync();
        Assert.True(content.Items.TryGetValue("burglars-pack", out var pack));
        Assert.True(pack.Mechanics?.IsKit);
        Assert.NotNull(pack.Mechanics!.KitContents);
        Assert.NotEmpty(pack.Mechanics.KitContents!);

        var state = CharacterCreationRules.CreateDraft(Guid.NewGuid());
        state = Apply(state, new CreationChoice(CreationChoiceKind.SelectClass, Id: "rogue"), content);
        state = Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SelectSkills,
                Ids: new[] { SkillIds.Acrobatics, SkillIds.Deception, SkillIds.SleightOfHand, SkillIds.Stealth }),
            content);
        state = Apply(state, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "criminal"), content);
        state = Apply(state, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"), content);
        state = Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: new Dictionary<Ability, int>
                {
                    [Ability.Strength] = 8,
                    [Ability.Dexterity] = 15,
                    [Ability.Constitution] = 14,
                    [Ability.Intelligence] = 12,
                    [Ability.Wisdom] = 10,
                    [Ability.Charisma] = 13,
                },
                BackgroundIncreases: new Dictionary<Ability, int>
                {
                    [Ability.Dexterity] = 2,
                    [Ability.Constitution] = 1,
                }),
            content);
        state = Apply(
            state,
            new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"),
            content);

        while (state.CurrentStep == CreationStep.FeaturesAndLanguages)
        {
            var options = CharacterCreationRules.GetStepOptions(state, content);
            var key = options.Metadata!["choiceKey"];
            var picks = options.Options
                .Select(option => option.Id)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(Math.Max(1, options.MaxSelections))
                .ToArray();
            Assert.NotEmpty(picks);
            state = Apply(
                state,
                new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: key, Ids: picks),
                content);
        }

        state = Apply(state, new CreationChoice(CreationChoiceKind.SetName, Id: "Vex", SecondaryId: "Neutral"), content);
        var completed = CharacterCreationRules.Complete(state, content, characterId: Guid.NewGuid());
        Assert.True(completed.Success, $"{completed.Error?.Code} {completed.Error?.Message}");
        var inventory = completed.Character!.Inventory.Items;

        Assert.DoesNotContain(inventory, entry => entry.ItemId == "burglars-pack");
        foreach (var expected in pack.Mechanics.KitContents!)
        {
            var entry = Assert.Single(inventory, entry => entry.ItemId == expected.ItemId);
            Assert.True(entry.Quantity >= expected.Quantity, $"Expected {expected.Quantity} {expected.ItemId}, found {entry.Quantity}.");
        }
    }

    [Fact]
    public async Task LegacySavedKitItem_ExpandsIntoContentsAndPreservesOtherItems()
    {
        var content = await this.LoadContentAsync();
        var inventory = InventoryRules.AddItem(InventoryState.Empty, content.Items, "burglars-pack").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "longsword").Inventory;

        var migrated = InventoryRules.ExpandLegacyStartingKits(inventory, content.Items, out var expanded);
        Assert.True(expanded);
        Assert.DoesNotContain(migrated.Items, entry => entry.ItemId == "burglars-pack");
        Assert.Contains(migrated.Items, entry => entry.ItemId == "longsword");
        Assert.Contains(migrated.Items, entry => entry.ItemId == "backpack");
        Assert.Contains(migrated.Items, entry => entry.ItemId == "ball-bearings");
        Assert.Contains(migrated.Items, entry => entry.ItemId == "bell");
        Assert.Contains(migrated.Items, entry => entry.ItemId == "candle" && entry.Quantity == 10);
        Assert.Contains(migrated.Items, entry => entry.ItemId == "crowbar");
        Assert.Contains(migrated.Items, entry => entry.ItemId == "lantern-hooded");
        Assert.Contains(migrated.Items, entry => entry.ItemId == "oil" && entry.Quantity == 7);
        Assert.Contains(migrated.Items, entry => entry.ItemId == "rations" && entry.Quantity == 5);
        Assert.Contains(migrated.Items, entry => entry.ItemId == "rope");
        Assert.Contains(migrated.Items, entry => entry.ItemId == "tinderbox");
        Assert.Contains(migrated.Items, entry => entry.ItemId == "waterskin");

        _ = InventoryRules.ExpandLegacyStartingKits(migrated, content.Items, out var expandedAgain);
        Assert.False(expandedAgain);
    }

    [Fact]
    public async Task StartingKitContentValidator_ValidatesKitChildrenAndQuantities()
    {
        var content = await this.LoadContentAsync();
        Assert.Empty(StartingKitContentValidator.Validate(content));

        var badPack = content.Items["burglars-pack"] with
        {
            Mechanics = content.Items["burglars-pack"].Mechanics! with
            {
                KitContents = new[] { new EquipmentItem("missing-item", 1), new EquipmentItem("bell", 0) },
            },
        };
        var altered = content with
        {
            Items = new Dictionary<string, ItemDefinition>(content.Items, StringComparer.OrdinalIgnoreCase)
            {
                [badPack.Id] = badPack,
            },
        };
        var errors = StartingKitContentValidator.Validate(altered);
        Assert.Contains(errors, error => error.Contains("missing-item", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Contains("quantity", StringComparison.Ordinal));
    }
}

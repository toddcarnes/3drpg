namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Xunit;

public sealed class CharacterManagementRulesTests
{
    private static readonly Lazy<GameContent> LazyContent = new(() =>
    {
        var fixture = new TestContentFixture();
        return new JsonContentLoader(fixture.ContentRoot).LoadAsync().GetAwaiter().GetResult();
    });

    private readonly TestCharacterFixture characters = new();

    private static GameContent Content => LazyContent.Value;

    [Fact]
    public void AttunementPrerequisites_AreStructuredEnforcedAndDescribed()
    {
        var wand = Content.Items["wand-of-the-war-mage-1-2-or-3"];
        var thrower = Content.Items["dwarven-thrower"];
        var avenger = Content.Items["holy-avenger"];
        Assert.Contains("Spellcaster", InventoryRules.DescribeAttunementPrerequisites(wand, Content)!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Dwarf", InventoryRules.DescribeAttunementPrerequisites(thrower, Content)!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Belt of Dwarvenkind", InventoryRules.DescribeAttunementPrerequisites(thrower, Content)!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Paladin", InventoryRules.DescribeAttunementPrerequisites(avenger, Content)!, StringComparison.OrdinalIgnoreCase);

        var fighter = this.characters.CreateLevelOne("fighter");
        var wizard = this.characters.CreateLevelOne("wizard");
        var paladin = this.characters.CreateLevelOne("paladin");
        var dwarf = this.characters.CreateLevelOne("fighter") with { SpeciesId = "dwarf" };

        Assert.False(InventoryRules.MeetsAttunementPrerequisites(fighter, wand, Content));
        Assert.True(InventoryRules.MeetsAttunementPrerequisites(wizard, wand, Content));
        Assert.False(InventoryRules.MeetsAttunementPrerequisites(fighter, avenger, Content));
        Assert.True(InventoryRules.MeetsAttunementPrerequisites(paladin, avenger, Content));
        Assert.True(InventoryRules.MeetsAttunementPrerequisites(dwarf, thrower, Content));
        Assert.False(InventoryRules.MeetsAttunementPrerequisites(fighter, thrower, Content));

        var beltInventory = InventoryRules.AddItem(InventoryState.Empty, Content.Items, "belt-of-dwarvenkind").Inventory;
        beltInventory = InventoryRules.Attune(beltInventory, Content.Items, "belt-of-dwarvenkind#1");
        var humanWithBelt = fighter with
        {
            SpeciesId = "human",
            Inventory = InventoryRules.AddItem(beltInventory, Content.Items, "dwarven-thrower").Inventory,
        };
        Assert.True(InventoryRules.MeetsAttunementPrerequisites(humanWithBelt, thrower, Content));

        var wandInventory = InventoryRules.AddItem(InventoryState.Empty, Content.Items, "wand-of-the-war-mage-1-2-or-3").Inventory;
        var wizardWithWand = wizard with { Inventory = wandInventory };
        Assert.False(InventoryRules.MeetsAttunementPrerequisites(fighter, wand, Content));
        Assert.Throws<InvalidOperationException>(() => InventoryRules.Attune(
            wandInventory,
            Content.Items,
            "wand-of-the-war-mage-1-2-or-3#1",
            item => InventoryRules.MeetsAttunementPrerequisites(fighter, item, Content)));
        var attuned = InventoryRules.Attune(
            wandInventory,
            Content.Items,
            "wand-of-the-war-mage-1-2-or-3#1",
            item => InventoryRules.MeetsAttunementPrerequisites(wizardWithWand, item, Content));
        Assert.True(InventoryRules.IsAttuned(attuned, "wand-of-the-war-mage-1-2-or-3#1"));
    }

    [Fact]
    public void AttunementPrerequisiteContent_ReferencesValidContent()
    {
        foreach (var item in Content.Items.Values)
        {
            var requirements = item.Mechanics?.Magic?.AttunementPrerequisites;
            if (requirements is null)
            {
                continue;
            }

            Assert.True(InventoryRules.RequiresAttunement(item));
            Assert.NotEmpty(requirements);
            foreach (var requirement in requirements)
            {
                foreach (var classId in requirement.ClassIds ?? Array.Empty<string>())
                {
                    Assert.True(Content.Classes.ContainsKey(classId), $"Unknown class '{classId}' on {item.Id}.");
                }

                foreach (var speciesId in requirement.SpeciesIds ?? Array.Empty<string>())
                {
                    Assert.True(Content.Species.ContainsKey(speciesId), $"Unknown species '{speciesId}' on {item.Id}.");
                }

                foreach (var itemId in requirement.AttunedItemIds ?? Array.Empty<string>())
                {
                    Assert.True(Content.Items.ContainsKey(itemId), $"Unknown required attuned item '{itemId}' on {item.Id}.");
                }
            }
        }
    }

    [Fact]
    public void LongRest_OpensOneShotPreparationWindowsAndClearsOnTimeRestOrConsume()
    {
        var wizard = this.characters.CreateLevelOne("wizard");
        var cantrips = new[] { "fire-bolt", "light", "prestidigitation" };
        var prepared = new[] { "magic-missile", "shield", "detect-magic", "charm-person" };
        var book = new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands", "chromatic-orb" };
        wizard = SpellRules.InitializeSpellcasting(wizard, Content, "wizard", cantrips, prepared, book);
        var fighter = this.characters.CreateLevelOne("fighter");
        var party = new Party(
            new[] { new PartyMember(wizard.Id, wizard.OwnerId), new PartyMember(fighter.Id, fighter.OwnerId) },
            Array.Empty<PartyMember>());
        var state = new GameState(
            Guid.NewGuid(),
            party,
            new Dictionary<Guid, Character> { [wizard.Id] = wizard, [fighter.Id] = fighter },
            GameClock.Zero,
            RngState.Create(42),
            CurrentSceneId: "collapsed-watchtower",
            Exploration: new ExplorationState
            {
                SceneId = "collapsed-watchtower",
                Positions = new Dictionary<Guid, GridPosition>
                {
                    [wizard.Id] = new GridPosition(2, 2),
                    [fighter.Id] = new GridPosition(1, 2),
                },
            });

        var started = ExplorationRules.StartRest(state, Content, RestKind.LongRest);
        Assert.True(started.Success, started.Error);
        Assert.Empty(started.State.Exploration!.SpellPreparationCharacters);
        var advanced = ExplorationRules.AdvanceTime(started.State, 8 * 3600);
        var completed = ExplorationRules.CompleteRest(advanced, Content);
        Assert.True(completed.Success, completed.Error);
        Assert.True(ExplorationRules.HasSpellPreparationWindow(completed.State, wizard.Id));
        Assert.False(ExplorationRules.HasSpellPreparationWindow(completed.State, fighter.Id));
        Assert.Single(completed.State.Exploration!.SpellPreparationCharacters);

        var consumed = ExplorationRules.ConsumeSpellPreparationWindow(completed.State, wizard.Id);
        Assert.False(ExplorationRules.HasSpellPreparationWindow(consumed, wizard.Id));

        var reopened = ExplorationRules.OpenSpellPreparationWindows(completed.State, Content);
        var movedTime = ExplorationRules.AdvanceTime(reopened, 1);
        Assert.Empty(movedTime.Exploration!.SpellPreparationCharacters);

        var restarted = ExplorationRules.StartRest(reopened, Content, RestKind.ShortRest);
        Assert.True(restarted.Success, restarted.Error);
        Assert.Empty(restarted.State.Exploration!.SpellPreparationCharacters);
        var shortDone = ExplorationRules.CompleteRest(ExplorationRules.AdvanceTime(restarted.State, 3600), Content);
        Assert.True(shortDone.Success, shortDone.Error);
        Assert.Empty(shortDone.State.Exploration!.SpellPreparationCharacters);

        var deadWizard = wizard with { IsDead = true };
        var deadState = completed.State with
        {
            Characters = new Dictionary<Guid, Character>(completed.State.Characters)
            {
                [wizard.Id] = deadWizard,
            },
        };
        Assert.Empty(ExplorationRules.OpenSpellPreparationWindows(deadState, Content).Exploration!.SpellPreparationCharacters);
    }

    [Fact]
    public void SaveCodec_RoundTripsGroundLootAndPreparationWindowsWithoutMigrationShims()
    {
        var wizard = this.characters.CreateLevelOne("wizard");
        wizard = SpellRules.InitializeSpellcasting(
            wizard,
            Content,
            "wizard",
            new[] { "fire-bolt", "light", "prestidigitation" },
            new[] { "magic-missile", "shield", "detect-magic", "charm-person" },
            new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands", "chromatic-orb" });
        var member = new PartyMember(wizard.Id, wizard.OwnerId);
        var loot = new GroundLoot(
            Guid.NewGuid(),
            "collapsed-watchtower",
            "Potion of Healing",
            new ItemEntry("potion-of-healing", 1, 2, null, null, true),
            37,
            3,
            4,
            0);
        var state = new GameState(
            Guid.NewGuid(),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [wizard.Id] = wizard },
            new GameClock(100),
            RngState.Create(7),
            CurrentSceneId: "collapsed-watchtower",
            Exploration: new ExplorationState
            {
                SceneId = "collapsed-watchtower",
                Positions = new Dictionary<Guid, GridPosition> { [wizard.Id] = new GridPosition(2, 2) },
                SpellPreparationCharacterIds = new[] { wizard.Id },
            },
            GroundLoot: new[] { loot });

        var bytes = SaveCodec.Serialize(state);
        var decoded = SaveCodec.Decode(bytes);
        var restoredLoot = Assert.Single(decoded.State.GroundLootItems);
        Assert.Equal(loot.LootId, restoredLoot.LootId);
        Assert.Equal(loot.SceneId, restoredLoot.SceneId);
        Assert.Equal(loot.Label, restoredLoot.Label);
        Assert.Equal(37, restoredLoot.CurrencyCopper);
        Assert.Equal(4, restoredLoot.Y);
        Assert.NotNull(restoredLoot.Item);
        Assert.Equal("potion-of-healing", restoredLoot.Item!.ItemId);
        Assert.Equal(2, restoredLoot.Item.Charges);
        Assert.Equal(new[] { wizard.Id }, decoded.State.Exploration!.SpellPreparationCharacters);
        Assert.Equal(SaveCodec.CurrentSchemaVersion, decoded.Envelope.SchemaVersion);
        Assert.Equal(11, SaveCodec.CurrentSchemaVersion);

        var previousSchema = SaveCodec.Serialize(state, schemaVersion: SaveCodec.CurrentSchemaVersion - 1);
        Assert.Throws<InvalidDataException>(() => SaveCodec.Decode(previousSchema));

        var invalidLoot = state with
        {
            GroundLoot = new[] { loot with { Item = new ItemEntry("missing-item", 1) } },
        };
        Assert.Contains(SaveCodec.ValidateContentReferences(invalidLoot, Content), error => error.Contains("Ground loot", StringComparison.OrdinalIgnoreCase));
        var invalidWindow = state with
        {
            Exploration = state.Exploration! with { SpellPreparationCharacterIds = new[] { Guid.NewGuid() } },
        };
        Assert.Contains(SaveCodec.ValidateContentReferences(invalidWindow, Content), error => error.Contains("spell-preparation window", StringComparison.OrdinalIgnoreCase));
    }
}

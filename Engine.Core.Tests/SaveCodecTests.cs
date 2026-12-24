namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using MessagePack;
using Xunit;

public sealed class SaveCodecTests
{
    private static readonly Lazy<GameContent> LazyContent = new(() =>
    {
        var fixture = new TestContentFixture();
        return new JsonContentLoader(fixture.ContentRoot).LoadAsync().GetAwaiter().GetResult();
    });

    private readonly TestCharacterFixture characterFixture = new();

    private static GameContent Content => LazyContent.Value;

    private GameState BuildRichState()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateCharacter("fighter", 3);
        var wizard = this.characterFixture.CreateCharacter("wizard", 2);
        fighter = fighter with
        {
            CurrentHp = 19,
            TemporaryHp = 4,
            Exhaustion = 1,
            Progression = fighter.Progression with
            {
                SubclassByClass = new Dictionary<string, string> { ["fighter"] = "champion" },
                FeatIds = new[] { "alert" },
                FeatureChoices = new Dictionary<string, IReadOnlyList<string>> { ["class:fighter:fighting-style-1"] = new[] { "defense" } },
                AbilityScoreIncreases = new[] { new AbilityScoreIncrease(Ability.Strength, 2, "ability-score-improvement-4") },
                FeatureResourceUses = new Dictionary<string, int> { ["second-wind-1"] = 1 },
                HitDiceSpent = new Dictionary<string, int> { ["fighter"] = 1 },
            },
            Spellcasting = SpellcastingState.Empty,
            ActiveEffects = new[]
            {
                new ActiveEffect
                {
                    Id = "blessed",
                    SourceId = "test",
                    ConditionId = null,
                    Duration = new EffectDuration(Engine.Core.Domain.DurationType.Rounds, 5, DurationBoundary.EndOfTurn, true),
                    Modifiers = new[] { new ModifierContribution("bless", 2, AdvantageState.Advantage) },
                    Stacking = EffectStacking.NoStack,
                    RepeatSaveAbility = Ability.Wisdom,
                    RepeatSaveDC = 14,
                },
            },
        };
        var inventory = fighter.Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "backpack").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "longsword").Inventory;
        inventory = InventoryRules.InsertIntoContainer(inventory, content.Items, "backpack#1", "longsword#1");
        inventory = InventoryRules.AddItem(inventory, content.Items, "chain-mail").Inventory;
        inventory = InventoryRules.Equip(inventory, content.Items, "chain-mail#1", EquipmentSlot.Armor);
        inventory = InventoryRules.AddItem(inventory, content.Items, "ring-of-protection").Inventory;
        inventory = InventoryRules.Attune(inventory, content.Items, "ring-of-protection#1");
        inventory = InventoryRules.AddCurrency(inventory, new Currency(Copper: 5, Silver: 4, Gold: 10));
        fighter = fighter with { Inventory = inventory };

        var wizardList = SpellRules.GetSpellList(wizard, content, "wizard");
        var cantrips = wizardList.Where(s => s.Level == 0).Take(3).Select(s => s.Id).ToArray();
        var prepared = new[] { "magic-missile", "shield", "detect-magic", "charm-person" };
        var spellbook = prepared.Concat(wizardList.Where(s => s.Level == 1).Select(s => s.Id).Where(id => !prepared.Contains(id)).Take(2)).ToArray();
        wizard = SpellRules.InitializeSpellcasting(wizard, content, "wizard", cantrips, prepared, spellbook);
        wizard = SpellRules.CastSpell(wizard, content, "detect-magic", new SpellCastSource(SpellCastSourceKind.SpellSlot, 1)).Character;

        var fighterMember = new PartyMember(fighter.Id, fighter.OwnerId);
        var wizardMember = new PartyMember(wizard.Id, wizard.OwnerId);
        var combatId = Guid.NewGuid();
        var monsterId = Guid.NewGuid();
        var combat = new CombatState(combatId)
        {
            Round = 2,
            SceneId = "collapsed-watchtower",
            InitiativeOrder = new[] { fighter.Id, monsterId },
            CurrentTurnIndex = 1,
            Phase = CombatPhase.Active,
            Combatants = new Dictionary<Guid, CombatantState>
            {
                [fighter.Id] = new CombatantState
                {
                    Id = fighter.Id,
                    Name = fighter.Name,
                    Team = "party",
                    IsPlayerCharacter = true,
                    Character = fighter,
                    Hp = fighter.CurrentHp,
                    MaxHp = fighter.MaxHp,
                    TempHp = fighter.TemporaryHp,
                    ArmorClass = 16,
                    Initiative = 15,
                    Speed = 30,
                    AbilityScores = fighter.AbilityScores,
                    SavingThrowBonuses = new Dictionary<Ability, int> { [Ability.Strength] = 5, [Ability.Dexterity] = 2 },
                    ActiveEffects = fighter.ActiveEffects,
                    Position = new GridPosition(1, 1),
                },
                [monsterId] = new CombatantState
                {
                    Id = monsterId,
                    Name = "Goblin",
                    Team = "monsters",
                    MonsterId = "goblin-warrior",
                    Hp = 7,
                    MaxHp = 10,
                    ArmorClass = 15,
                    Initiative = 12,
                    Speed = 30,
                    Resistances = new[] { DamageType.Poison },
                    Position = new GridPosition(2, 1),
                },
            },
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [fighter.Id] = CombatantAllowances.None,
                [monsterId] = new CombatantAllowances(1, 1, 1, 30, true),
            },
        };
        var exploration = new ExplorationState
        {
            SceneId = "collapsed-watchtower",
            Positions = new Dictionary<Guid, GridPosition> { [fighter.Id] = new GridPosition(1, 1), [wizard.Id] = new GridPosition(2, 2) },
            Traps = new Dictionary<string, TrapRuntimeState> { ["spike-trap"] = new("spike-trap", Detected: true, Disarmed: true) },
            Doors = new Dictionary<string, DoorRuntimeState> { ["entry-door"] = new("entry-door", Open: true, Unlocked: true) },
            LastEncounterCheckSeconds = new Dictionary<string, long> { ["goblin-warrens"] = 120 },
            LastLongRestCompletedSeconds = 50,
            ActiveRest = new RestProgress(RestKind.LongRest, 100, 1, true),
        };
        return new GameState(
            Guid.NewGuid(),
            new Party(new[] { fighterMember }, new[] { fighterMember, wizardMember }),
            new Dictionary<Guid, Character> { [fighter.Id] = fighter, [wizard.Id] = wizard },
            new GameClock(1234),
            new RngState(987654321, 77),
            "collapsed-watchtower",
            combat,
            new WorldState
            {
                Flags = new Dictionary<string, bool> { ["door-open"] = true, ["quest-started"] = false },
                Counters = new Dictionary<string, int> { ["deaths"] = 2 },
            },
            new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc),
            exploration);
    }

    [Fact]
    public void SerializeAndDecode_RoundTripsFullGameStateDeterministically()
    {
        var state = this.BuildRichState();
        var bytes1 = SaveCodec.Serialize(state, "content-fp", compress: false);
        var bytes2 = SaveCodec.Serialize(state, "content-fp", compress: false);
        Assert.Equal(bytes1, bytes2);

        var decoded = SaveCodec.Decode(bytes1);
        var restored = decoded.State;
        Assert.Equal(state.GameId, restored.GameId);
        Assert.Equal(state.Clock, restored.Clock);
        Assert.Equal(state.Rng, restored.Rng);
        Assert.Equal(state.CurrentSceneId, restored.CurrentSceneId);
        Assert.Equal(state.Timestamp, restored.Timestamp);
        Assert.Equal(state.Party.Active.Select(m => m.CharacterId), restored.Party.Active.Select(m => m.CharacterId));
        Assert.Equal(state.Party.Roster.Select(m => m.CharacterId), restored.Party.Roster.Select(m => m.CharacterId));
        Assert.Equal("content-fp", decoded.Envelope.ContentFingerprint);
        Assert.Equal(2, restored.Characters.Count);

        var fighter = restored.Characters[state.Party.Active[0].CharacterId];
        var originalFighter = state.Characters[state.Party.Active[0].CharacterId];
        Assert.Equal(originalFighter.Name, fighter.Name);
        Assert.Equal(originalFighter.CurrentHp, fighter.CurrentHp);
        Assert.Equal(originalFighter.TemporaryHp, fighter.TemporaryHp);
        Assert.Equal(originalFighter.Exhaustion, fighter.Exhaustion);
        Assert.Equal(originalFighter.Progression.FeatIds, fighter.Progression.FeatIds);
        Assert.Equal(originalFighter.Progression.FeatureChoices, fighter.Progression.FeatureChoices);
        Assert.Equal(originalFighter.Progression.FeatureResourceUses["second-wind-1"], fighter.Progression.FeatureResourceUses["second-wind-1"]);
        Assert.Equal(originalFighter.Progression.HitDiceSpent["fighter"], fighter.Progression.HitDiceSpent["fighter"]);
        Assert.Equal(originalFighter.Progression.AbilityScoreIncreases.Single(), fighter.Progression.AbilityScoreIncreases.Single());
        Assert.Equal(originalFighter.Inventory.Currency.TotalCopper, fighter.Inventory.Currency.TotalCopper);
        Assert.Equal(originalFighter.Inventory.Equipped.Select(e => (e.Slot, e.EntryId)), fighter.Inventory.Equipped.Select(e => (e.Slot, e.EntryId)));
        Assert.Contains("ring-of-protection#1", fighter.Inventory.AttunedIds);
        Assert.Contains(fighter.Inventory.Items, item => item.ItemId == "backpack" && item.Contents!.Single().ItemId == "longsword");
        Assert.Equal(16, InventoryRules.GetArmorClass(fighter.Inventory, Content.Items, fighter.AbilityScores));
        Assert.Single(fighter.ActiveEffects);
        Assert.Equal(originalFighter.ActiveEffects[0].Modifiers[0].Bonus, fighter.ActiveEffects[0].Modifiers[0].Bonus);
        Assert.Equal(originalFighter.ActiveEffects[0].Duration, fighter.ActiveEffects[0].Duration);
        Assert.Equal(originalFighter.ActiveEffects[0].RepeatSaveDC, fighter.ActiveEffects[0].RepeatSaveDC);

        var wizard = restored.Characters.Values.Single(c => c.ClassId == "wizard");
        var originalWizard = state.Characters.Values.Single(c => c.ClassId == "wizard");
        Assert.Equal(originalWizard.Spellcasting.Cantrips, wizard.Spellcasting.Cantrips);
        Assert.Equal(originalWizard.Spellcasting.PreparedSpells, wizard.Spellcasting.PreparedSpells);
        Assert.Equal(originalWizard.Spellcasting.Spellbook, wizard.Spellcasting.Spellbook);
        Assert.Equal(originalWizard.Spellcasting.SlotsRemaining.OrderBy(e => e.Key), wizard.Spellcasting.SlotsRemaining.OrderBy(e => e.Key));
        Assert.Equal("detect-magic", wizard.Spellcasting.ActiveConcentrationSpellId);
        Assert.Equal(originalWizard.Spellcasting.ActiveConcentrationDuration, wizard.Spellcasting.ActiveConcentrationDuration);

        Assert.NotNull(restored.ActiveCombat);
        Assert.Equal(state.ActiveCombat!.CombatId, restored.ActiveCombat!.CombatId);
        Assert.Equal(2, restored.ActiveCombat.Round);
        Assert.Equal(state.ActiveCombat.InitiativeOrder, restored.ActiveCombat.InitiativeOrder);
        Assert.Equal(state.ActiveCombat.CurrentTurnIndex, restored.ActiveCombat.CurrentTurnIndex);
        Assert.Equal(state.ActiveCombat.Allowances.Values.Single(a => a.Actions == 1).MovementFeet, restored.ActiveCombat.Allowances.Values.Single(a => a.Actions == 1).MovementFeet);
        Assert.Contains(restored.ActiveCombat.Combatants.Values, c => c.MonsterId == "goblin-warrior" && c.Resistances.Contains(DamageType.Poison));
        Assert.Equal(state.WorldState!.Flags["door-open"], restored.WorldState!.Flags["door-open"]);
        Assert.Equal(2, restored.WorldState.Counters["deaths"]);
        Assert.NotNull(restored.Exploration);
        Assert.True(restored.Exploration!.Traps["spike-trap"].Disarmed);
        Assert.True(restored.Exploration.Doors["entry-door"].Open);
        Assert.Equal(120, restored.Exploration.LastEncounterCheckSeconds["goblin-warrens"]);
        Assert.Equal(RestKind.LongRest, restored.Exploration.ActiveRest!.Kind);
        Assert.Equal(50, restored.Exploration.LastLongRestCompletedSeconds);
    }

    [Fact]
    public void CompressedEnvelope_RoundTrips()
    {
        var state = this.BuildRichState();
        var bytes = SaveCodec.Serialize(state, compress: true);
        var decoded = SaveCodec.Decode(bytes);
        Assert.True(decoded.Envelope.Compressed);
        Assert.Equal(state.GameId, decoded.State.GameId);
        Assert.Equal(state.Clock, decoded.State.Clock);
    }

    [Fact]
    public void Decode_RejectsChecksumMismatchNewerVersionsAndGarbage()
    {
        var state = this.BuildRichState();
        var envelope = MessagePackSerializer.Deserialize<SaveEnvelope>(SaveCodec.Serialize(state));
        envelope.Checksum = new string('0', 64);
        var corrupt = MessagePackSerializer.Serialize(envelope);
        Assert.Throws<InvalidDataException>(() => SaveCodec.Decode(corrupt));

        var newer = MessagePackSerializer.Deserialize<SaveEnvelope>(SaveCodec.Serialize(state));
        newer.SchemaVersion = SaveCodec.CurrentSchemaVersion + 1;
        Assert.Throws<InvalidDataException>(() => SaveCodec.Decode(MessagePackSerializer.Serialize(newer)));

        var newerEnvelope = MessagePackSerializer.Deserialize<SaveEnvelope>(SaveCodec.Serialize(state));
        newerEnvelope.EnvelopeVersion = SaveCodec.CurrentEnvelopeVersion + 1;
        Assert.Throws<InvalidDataException>(() => SaveCodec.Decode(MessagePackSerializer.Serialize(newerEnvelope)));

        Assert.Throws<InvalidDataException>(() => SaveCodec.Decode(new byte[] { 1, 2, 3 }));
    }

    [Fact]
    public void Decode_AppliesChainedUpcastersAndFailsWhenMissing()
    {
        var state = this.BuildRichState();
        var oldBytes = SaveCodec.Serialize(state, schemaVersion: 0);
        Assert.Throws<InvalidDataException>(() => SaveCodec.Decode(oldBytes));
        var upcasters = Enumerable.Range(0, SaveCodec.CurrentSchemaVersion)
            .Select(version => (ISaveUpcaster)new TestUpcaster(version, version + 1))
            .ToArray();
        var decoded = SaveCodec.Decode(oldBytes, upcasters);
        Assert.Contains(decoded.Dto.WorldState!.Flags, f => f.Key == "upcasted" && f.Value);
        Assert.NotEmpty(decoded.Warnings);
        Assert.Equal(state.GameId, decoded.State.GameId);
        Assert.NotNull(decoded.Envelope);

        // Schema v1 (pre-#64) is intentionally rejected: breaking pre-release schema cleanup.
        var previousSchema = SaveCodec.Serialize(state, schemaVersion: SaveCodec.CurrentSchemaVersion - 1);
        Assert.Throws<InvalidDataException>(() => SaveCodec.Decode(previousSchema));
    }

    [Fact]
    public void ValidateContentReferences_ReportsMissingReferences()
    {
        var state = this.BuildRichState();
        Assert.Empty(SaveCodec.ValidateContentReferences(state, Content));

        var fighterId = state.Party.Active[0].CharacterId;
        var missingItem = state.Characters[fighterId] with
        {
            Inventory = state.Characters[fighterId].Inventory with { Items = new[] { new ItemEntry("missing-item", 1, 0, "missing#1") } },
        };
        var badState = state with
        {
            Characters = new Dictionary<Guid, Character>(state.Characters) { [fighterId] = missingItem },
            CurrentSceneId = "missing-scene",
        };
        var errors = SaveCodec.ValidateContentReferences(badState, Content);
        Assert.Contains(errors, e => e.Contains("missing item", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("missing-scene", StringComparison.OrdinalIgnoreCase));

        var missingClass = missingItem with { ClassId = "not-a-class", SpeciesId = "not-a-species", BackgroundId = "not-a-background" };
        var errors2 = SaveCodec.ValidateContentReferences(state with { Characters = new Dictionary<Guid, Character> { [fighterId] = missingClass } }, Content);
        Assert.Contains(errors2, e => e.Contains("missing class", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors2, e => e.Contains("missing species", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors2, e => e.Contains("missing background", StringComparison.OrdinalIgnoreCase));
    }

    [FsCheck.Xunit.Property(MaxTest = 30)]
    public bool Serialization_IsDeterministicAndPreservesClockAndRng(int rawClock, int rawSeed)
    {
        var fixture = new TestCharacterFixture();
        var fighter = fixture.CreateLevelOne("fighter");
        var member = new PartyMember(fighter.Id, fighter.OwnerId);
        var state = new GameState(
            Guid.NewGuid(),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [fighter.Id] = fighter },
            new GameClock((long)(Math.Abs((long)rawClock) % 1_000_000)),
            new RngState((ulong)(Math.Abs((long)rawSeed) + 1), 9));
        var first = SaveCodec.Serialize(state);
        var second = SaveCodec.Serialize(state);
        var decoded = SaveCodec.Decode(first);
        return first.AsSpan().SequenceEqual(second)
            && decoded.State.Clock == state.Clock
            && decoded.State.Rng == state.Rng;
    }

    private sealed class TestUpcaster : ISaveUpcaster
    {
        public TestUpcaster(int from, int to)
        {
            this.FromSchemaVersion = from;
            this.ToSchemaVersion = to;
        }

        public int FromSchemaVersion { get; }

        public int ToSchemaVersion { get; }

        public GameStateDto Upcast(GameStateDto dto)
        {
            dto.WorldState ??= new WorldStateDto();
            if (!dto.WorldState.Flags.Any(f => f.Key == "upcasted"))
            {
                dto.WorldState.Flags.Add(new StringBoolDto { Key = "upcasted", Value = true });
            }

            return dto;
        }
    }
}

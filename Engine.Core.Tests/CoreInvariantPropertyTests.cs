namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using FsCheck.Xunit;

/// <summary>
/// High-iteration FsCheck property-based tests verifying core SRD 5.2.1 rules invariants:
/// damage non-negativity, HP bounds, concentration loss on incapacitation/death,
/// initiative determinism, spell slot caps, and encumbrance speed penalties.
/// </summary>
public sealed class CoreInvariantPropertyTests
{
    private static readonly TestScenarioFixture Fixture = new();

    private static readonly DamageType[] AllDamageTypes = Enum.GetValues<DamageType>();

    private static readonly string[] IncapacitatingConditions =
    {
        "incapacitated",
        "paralyzed",
        "petrified",
        "stunned",
        "unconscious",
    };

    private static readonly string[] CasterClassIds =
    {
        "bard",
        "cleric",
        "druid",
        "paladin",
        "ranger",
        "sorcerer",
        "warlock",
        "wizard",
    };

    [Property(MaxTest = 200)]
    public bool Damage_IsNeverNegative_AcrossResistanceImmunityAndTempHp(
        int rawSeed,
        int rawDamageTypeIndex,
        bool resistant,
        bool immune,
        int rawTempHp,
        int rawDiceCount,
        int rawBonus)
    {
        var content = Fixture.Content;
        var damageType = AllDamageTypes[Math.Abs(rawDamageTypeIndex) % AllDamageTypes.Length];
        var tempHp = Math.Abs(rawTempHp) % 30;
        var diceCount = (Math.Abs(rawDiceCount) % 4) + 1;
        var bonus = (rawBonus % 15) - 5;

        var fighter = Fixture.Characters.CreateLevelOne("fighter");
        var state = CreateSingleCharacterState(fighter);
        var started = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("owlbear", new GridPosition(1, 0)) });
        var monsterId = started.Combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var monster = started.Combat.Combatants[monsterId] with
        {
            TempHp = tempHp,
            Resistances = resistant ? new[] { damageType } : Array.Empty<DamageType>(),
            Immunities = immune ? new[] { damageType } : Array.Empty<DamageType>(),
        };

        var combat = started.Combat with
        {
            InitiativeOrder = new[] { fighter.Id, monsterId },
            CurrentTurnIndex = 0,
            Combatants = new Dictionary<Guid, CombatantState>(started.Combat.Combatants) { [monsterId] = monster },
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [fighter.Id] = CombatantAllowances.ForTurn(30),
                [monsterId] = CombatantAllowances.None,
            },
        };

        var action = new CombatAction(
            CombatActionKind.Attack,
            fighter.Id,
            TargetId: monsterId,
            AttackBonus: 50,
            DamageDice: new DiceExpression(diceCount, 8, bonus),
            DamageType: damageType);

        var rng = RngState.Create((ulong)(Math.Abs((long)rawSeed) + 1));
        var result = CombatRules.Apply(combat, action, new CombatContext(content), rng);
        if (!result.Success)
        {
            return false;
        }

        var updated = result.State.Combatants[monsterId];
        var damageEvents = (result.Events ?? Array.Empty<CombatEvent>())
            .Where(e => e.Kind == "damage" && e.Amount.HasValue)
            .ToArray();

        var eventsNonNegative = damageEvents.All(e => e.Amount!.Value >= 0);
        var immuneTookZero = !immune || (updated.Hp == monster.Hp && updated.TempHp == monster.TempHp);
        var hpDidNotIncrease = updated.Hp <= monster.Hp && updated.TempHp <= monster.TempHp;
        var hpInBounds = updated.Hp >= 0 && updated.Hp <= updated.MaxHp && updated.TempHp >= 0;

        return eventsNonNegative && immuneTookZero && hpDidNotIncrease && hpInBounds;
    }

    [Property(MaxTest = 200)]
    public bool Healing_NeverExceedsMaxHp_WhilePreservingTempHp(
        int rawSeed,
        int rawMissingHp,
        int rawTempHp,
        int rawSlotLevel)
    {
        var content = Fixture.Content;
        var slotLevel = (Math.Abs(rawSlotLevel) % 3) + 1;
        var tempHp = Math.Abs(rawTempHp) % 25;

        var partyState = Fixture.CreateClassicPartyState(level: 5, seed: (ulong)(Math.Abs((long)rawSeed) + 1));
        var cleric = partyState.Characters.Values.Single(c => c.ClassId == "cleric");
        var fighter = partyState.Characters.Values.Single(c => c.ClassId == "fighter");

        var started = CombatRules.StartCombat(partyState, content, new[] { new MonsterSpawn("goblin-warrior", new GridPosition(4, 0)) });
        var fighterCombatant = started.Combat.Combatants[fighter.Id];
        var missing = Math.Abs(rawMissingHp) % Math.Max(1, fighterCombatant.MaxHp);
        var damagedFighter = fighterCombatant with
        {
            Hp = Math.Max(1, fighterCombatant.MaxHp - missing),
            TempHp = tempHp,
        };

        var order = new[] { cleric.Id }.Concat(started.Combat.InitiativeOrder.Where(id => id != cleric.Id)).ToArray();
        var combat = started.Combat with
        {
            InitiativeOrder = order,
            CurrentTurnIndex = 0,
            Combatants = new Dictionary<Guid, CombatantState>(started.Combat.Combatants) { [fighter.Id] = damagedFighter },
            Allowances = new Dictionary<Guid, CombatantAllowances>(started.Combat.Allowances)
            {
                [cleric.Id] = CombatantAllowances.ForTurn(30),
            },
        };

        var action = new CombatAction(
            CombatActionKind.CastSpell,
            cleric.Id,
            TargetId: fighter.Id,
            SpellId: "cure-wounds",
            SpellSource: new SpellCastSource(SpellCastSourceKind.SpellSlot, slotLevel));

        var rng = RngState.Create((ulong)(Math.Abs((long)rawSeed) + 17));
        var result = CombatRules.Apply(combat, action, new CombatContext(content), rng);
        if (!result.Success)
        {
            return false;
        }

        var healed = result.State.Combatants[fighter.Id];
        return healed.Hp >= damagedFighter.Hp
            && healed.Hp <= healed.MaxHp
            && healed.TempHp == tempHp;
    }

    [Property(MaxTest = 200)]
    public bool Concentration_IsAlwaysLost_OnZeroHpOrDeath(int rawSeed, bool instantDeath)
    {
        var content = Fixture.Content;
        var wizard = Fixture.Characters.CreateCharacter(
            "wizard",
            level: 3,
            abilityScores: new AbilityScores(8, 14, 20, 16, 12, 10));
        wizard = wizard with
        {
            Spellcasting = wizard.Spellcasting with
            {
                ActiveConcentrationSpellId = "bless",
                ActiveConcentrationDuration = new EffectDuration(Engine.Core.Domain.DurationType.Minutes, 1),
            },
        };

        var state = CreateSingleCharacterState(wizard);
        var started = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("ogre", new GridPosition(1, 0)) });
        var monsterId = started.Combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var wizardCombatant = started.Combat.Combatants[wizard.Id];

        var combat = started.Combat with
        {
            InitiativeOrder = new[] { monsterId, wizard.Id },
            CurrentTurnIndex = 0,
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [monsterId] = CombatantAllowances.ForTurn(40),
                [wizard.Id] = CombatantAllowances.None,
            },
        };

        var flatDamage = instantDeath ? wizardCombatant.MaxHp * 3 : wizardCombatant.Hp;
        var action = new CombatAction(
            CombatActionKind.Attack,
            monsterId,
            TargetId: wizard.Id,
            SaveAbility: Ability.Dexterity,
            SaveDC: 50,
            DamageDice: new DiceExpression(1, 4, flatDamage),
            DamageType: DamageType.Bludgeoning);

        var rng = RngState.Create((ulong)(Math.Abs((long)rawSeed) + 1));
        var result = CombatRules.Apply(combat, action, new CombatContext(content), rng);
        if (!result.Success)
        {
            return false;
        }

        var updatedWizard = result.State.Combatants[wizard.Id];
        return updatedWizard.Hp == 0
            && updatedWizard.Character is not null
            && updatedWizard.Character.Spellcasting.ActiveConcentrationSpellId is null;
    }

    [Property(MaxTest = 200)]
    public bool Concentration_IsAlwaysLost_WhenIncapacitatingConditionApplied(int rawSeed, int rawConditionIndex)
    {
        var content = Fixture.Content;
        var conditionId = IncapacitatingConditions[Math.Abs(rawConditionIndex) % IncapacitatingConditions.Length];
        var wizard = Fixture.Characters.CreateCharacter(
            "wizard",
            level: 3,
            abilityScores: new AbilityScores(8, 14, 16, 16, 12, 10));
        wizard = wizard with
        {
            Spellcasting = wizard.Spellcasting with
            {
                ActiveConcentrationSpellId = "hold-person",
                ActiveConcentrationDuration = new EffectDuration(Engine.Core.Domain.DurationType.Minutes, 1),
            },
        };

        var state = CreateSingleCharacterState(wizard);
        var started = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("goblin-boss", new GridPosition(1, 0)) });
        var monsterId = started.Combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;

        var combat = started.Combat with
        {
            InitiativeOrder = new[] { monsterId, wizard.Id },
            CurrentTurnIndex = 0,
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [monsterId] = CombatantAllowances.ForTurn(30),
                [wizard.Id] = CombatantAllowances.None,
            },
        };

        var action = new CombatAction(
            CombatActionKind.Attack,
            monsterId,
            TargetId: wizard.Id,
            SaveAbility: Ability.Wisdom,
            SaveDC: 50,
            ConditionId: conditionId,
            DurationRounds: 3);

        var rng = RngState.Create((ulong)(Math.Abs((long)rawSeed) + 1));
        var result = CombatRules.Apply(combat, action, new CombatContext(content), rng);
        if (!result.Success)
        {
            return false;
        }

        var updatedWizard = result.State.Combatants[wizard.Id];
        return updatedWizard.Character is not null
            && updatedWizard.Character.Spellcasting.ActiveConcentrationSpellId is null;
    }

    [Property(MaxTest = 200)]
    public bool InitiativeOrder_IsDeterministic_GivenSameSeedAndCombatants(int rawSeed, int rawLevel)
    {
        var level = (Math.Abs(rawLevel) % 5) + 1;
        var seed = (ulong)(Math.Abs((long)rawSeed) + 1);
        var state = Fixture.CreateClassicPartyState(level, seed);
        var spawns = new[]
        {
            new MonsterSpawn("goblin-warrior", new GridPosition(2, 0), Name: "Goblin 1"),
            new MonsterSpawn("goblin-boss", new GridPosition(3, 0), Name: "Goblin Boss"),
            new MonsterSpawn("owlbear", new GridPosition(4, 1), Name: "Owlbear"),
        };

        var first = CombatRules.StartCombat(state, Fixture.Content, spawns);
        var second = CombatRules.StartCombat(state, Fixture.Content, spawns);
        if (!first.Success || !second.Success)
        {
            return false;
        }

        var firstInits = first.Combat.Combatants.Values
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .Select(c => (c.Name, c.Initiative))
            .ToArray();
        var secondInits = second.Combat.Combatants.Values
            .OrderBy(c => c.Name, StringComparer.Ordinal)
            .Select(c => (c.Name, c.Initiative))
            .ToArray();
        var firstPlayerOrder = first.Combat.InitiativeOrder
            .Where(id => first.Combat.Combatants[id].IsPlayerCharacter)
            .ToArray();
        var secondPlayerOrder = second.Combat.InitiativeOrder
            .Where(id => second.Combat.Combatants[id].IsPlayerCharacter)
            .ToArray();
        var firstOrderValues = first.Combat.InitiativeOrder
            .Select(id => first.Combat.Combatants[id].Initiative)
            .ToArray();
        var sortedDescending = firstOrderValues
            .SequenceEqual(firstOrderValues.OrderByDescending(v => v));

        return firstInits.SequenceEqual(secondInits)
            && firstPlayerOrder.SequenceEqual(secondPlayerOrder)
            && sortedDescending;
    }

    [Property(MaxTest = 200)]
    public bool SpellSlots_NeverExceedClassTableMaximum_AcrossRestAndCasting(
        int rawClassIndex,
        int rawLevel,
        bool shortRestOnly)
    {
        var content = Fixture.Content;
        var classId = CasterClassIds[Math.Abs(rawClassIndex) % CasterClassIds.Length];
        var level = (Math.Abs(rawLevel) % 20) + 1;

        var character = Fixture.Characters.CreateCharacter(classId, level);
        var fullSlots = SpellRules.RecoverSlots(character, content, ProgressionRestKind.LongRest).Spellcasting.SlotsRemaining;

        var partialSlots = fullSlots.ToDictionary(kvp => kvp.Key, kvp => Math.Max(0, kvp.Value - 1));
        character = character with
        {
            Spellcasting = character.Spellcasting with { SlotsRemaining = partialSlots },
        };

        var recovered = SpellRules.RecoverSlots(
            character,
            content,
            shortRestOnly ? ProgressionRestKind.ShortRest : ProgressionRestKind.LongRest);

        foreach (var (slotLevel, remaining) in recovered.Spellcasting.SlotsRemaining)
        {
            var tableMax = fullSlots.TryGetValue(slotLevel, out var cap) ? cap : 0;
            if (remaining < 0 || remaining > tableMax)
            {
                return false;
            }
        }

        return true;
    }

    [Property(MaxTest = 200)]
    public bool Encumbrance_SpeedPenalty_MatchesThresholdsExactly(
        int rawStrength,
        int rawBaseSpeed,
        int rawCarriedPounds,
        bool dragging)
    {
        var strength = (Math.Abs(rawStrength) % 25) + 3;
        var baseSpeed = ((Math.Abs(rawBaseSpeed) % 6) + 2) * 5;
        var carriedPounds = Math.Abs(rawCarriedPounds) % 400;

        var abilities = new AbilityScores(strength, 10, 10, 10, 10, 10);
        var settings = new InventorySettings { EncumbranceVariant = true };
        var catalog = new Dictionary<string, ItemDefinition>
        {
            ["iron-weight"] = new ItemDefinition(
                "iron-weight",
                "Iron Weight",
                "One-pound calibration weight.",
                ItemType.AdventuringGear,
                Weight: 1,
                Value: 0,
                Rarity.Common,
                RequiresAttunement: false),
        };

        var inventory = InventoryState.Empty with { Settings = settings };
        if (carriedPounds > 0)
        {
            inventory = InventoryRules.AddItem(inventory, catalog, "iron-weight", carriedPounds).Inventory;
        }

        var actualSpeed = InventoryRules.GetSpeed(
            baseSpeed,
            inventory,
            catalog,
            abilities,
            Size.Medium,
            settings,
            draggingLiftingPushing: dragging);

        var carryCapacity = strength * 15.0;
        int expectedSpeed;
        if (dragging && carriedPounds > carryCapacity)
        {
            expectedSpeed = 5;
        }
        else if (carriedPounds > strength * 10.0)
        {
            expectedSpeed = Math.Max(0, baseSpeed - 20);
        }
        else if (carriedPounds > strength * 5.0)
        {
            expectedSpeed = Math.Max(0, baseSpeed - 10);
        }
        else
        {
            expectedSpeed = baseSpeed;
        }

        return actualSpeed == expectedSpeed;
    }

    private static GameState CreateSingleCharacterState(Character character)
    {
        var member = new PartyMember(character.Id, character.OwnerId);
        return new GameState(
            Guid.NewGuid(),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [character.Id] = character },
            GameClock.Zero,
            RngState.Create(1),
            Exploration: new ExplorationState
            {
                SceneId = null,
                Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(0, 0) },
            });
    }
}
namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;

/// <summary>
/// Reusable fixture providing standard SRD monsters, spells, parties, and combat scenarios
/// (ambush, boss fight, horde) for unit, property-based, and integration tests.
/// </summary>
public sealed class TestScenarioFixture
{
    public TestCharacterFixture Characters { get; } = new();

    public GameContent Content => this.Characters.Content;

    public MonsterDefinition GoblinWarrior => this.Content.Monsters["goblin-warrior"];

    public MonsterDefinition GoblinBoss => this.Content.Monsters["goblin-boss"];

    public MonsterDefinition BugbearWarrior => this.Content.Monsters["bugbear-warrior"];

    public MonsterDefinition Ogre => this.Content.Monsters["ogre"];

    public MonsterDefinition Owlbear => this.Content.Monsters["owlbear"];

    public MonsterDefinition Skeleton => this.Content.Monsters["skeleton"];

    public SpellDefinition Fireball => this.Content.Spells["fireball"];

    public SpellDefinition HealingWord => this.Content.Spells["healing-word"];

    public SpellDefinition Shield => this.Content.Spells["shield"];

    public SpellDefinition Bless => this.Content.Spells["bless"];

    public SpellDefinition HoldPerson => this.Content.Spells["hold-person"];

    public SpellDefinition MagicMissile => this.Content.Spells["magic-missile"];

    public SpellDefinition CureWounds => this.Content.Spells["cure-wounds"];

    public IReadOnlyList<MonsterDefinition> StandardMonsters =>
        new[]
        {
            this.GoblinWarrior,
            this.GoblinBoss,
            this.BugbearWarrior,
            this.Ogre,
            this.Owlbear,
            this.Skeleton,
        };

    public IReadOnlyList<SpellDefinition> StandardSpells =>
        new[]
        {
            this.Fireball,
            this.HealingWord,
            this.Shield,
            this.Bless,
            this.HoldPerson,
            this.MagicMissile,
            this.CureWounds,
        };

    public GameState CreateClassicPartyState(int level = 3, ulong seed = 42)
    {
        var fighter = this.Characters.CreateCharacter(
            "fighter",
            level,
            new AbilityScores(16, 14, 15, 10, 12, 8),
            name: "Alden",
            backgroundId: "soldier");
        var cleric = this.InitializeCaster(
            this.Characters.CreateCharacter(
                "cleric",
                level,
                new AbilityScores(14, 10, 14, 10, 16, 12),
                name: "Bryn",
                backgroundId: "acolyte"),
            "cleric",
            new[] { "bless", "cure-wounds", "healing-word", "hold-person" });
        var rogue = this.Characters.CreateCharacter(
            "rogue",
            level,
            new AbilityScores(10, 16, 14, 12, 12, 14),
            name: "Cora",
            backgroundId: "criminal");
        var wizard = this.InitializeCaster(
            this.Characters.CreateCharacter(
                "wizard",
                level,
                new AbilityScores(8, 14, 14, 16, 12, 10),
                name: "Dorian",
                backgroundId: "sage"),
            "wizard",
            new[] { "fireball", "magic-missile", "shield", "hold-person" });

        var characters = new[] { fighter, cleric, rogue, wizard };
        var partyMembers = characters.Select(c => new PartyMember(c.Id, c.OwnerId)).ToArray();
        var positions = new Dictionary<Guid, GridPosition>
        {
            [fighter.Id] = new GridPosition(0, 0),
            [cleric.Id] = new GridPosition(0, 1),
            [rogue.Id] = new GridPosition(1, 0),
            [wizard.Id] = new GridPosition(1, 1),
        };

        return new GameState(
            Guid.NewGuid(),
            new Party(partyMembers, partyMembers),
            characters.ToDictionary(c => c.Id, c => c),
            GameClock.Zero,
            RngState.Create(seed),
            Exploration: new ExplorationState { SceneId = null, Positions = positions });
    }

    public CombatScenario CreateAmbushScenario(int partyLevel = 1, ulong seed = 101)
    {
        var state = this.CreateClassicPartyState(partyLevel, seed);
        var surprised = state.Characters.Keys.ToDictionary(id => id, _ => true);
        var spawns = new[]
        {
            new MonsterSpawn("goblin-warrior", new GridPosition(2, 0), Name: "Goblin Ambush 1"),
            new MonsterSpawn("goblin-warrior", new GridPosition(2, 1), Name: "Goblin Ambush 2"),
            new MonsterSpawn("goblin-boss", new GridPosition(3, 0), Name: "Goblin Boss"),
        };

        var started = CombatRules.StartCombat(state, this.Content, spawns, surprised);
        if (!started.Success)
        {
            throw new InvalidOperationException($"Failed to create ambush scenario: {started.Error}");
        }

        return new CombatScenario(
            "ambush",
            state,
            started.Combat,
            started.Rng,
            started.Events ?? Array.Empty<CombatEvent>());
    }

    public CombatScenario CreateBossFightScenario(int partyLevel = 3, ulong seed = 202)
    {
        var state = this.CreateClassicPartyState(partyLevel, seed);
        var spawns = new[]
        {
            new MonsterSpawn("owlbear", new GridPosition(3, 1), Name: "Alpha Owlbear"),
        };

        var started = CombatRules.StartCombat(state, this.Content, spawns);
        if (!started.Success)
        {
            throw new InvalidOperationException($"Failed to create boss fight scenario: {started.Error}");
        }

        return new CombatScenario(
            "boss-fight",
            state,
            started.Combat,
            started.Rng,
            started.Events ?? Array.Empty<CombatEvent>());
    }

    public CombatScenario CreateHordeScenario(int partyLevel = 3, ulong seed = 303)
    {
        var state = this.CreateClassicPartyState(partyLevel, seed);
        var spawns = new[]
        {
            new MonsterSpawn("goblin-minion", new GridPosition(2, 0), Name: "Goblin Minion 1"),
            new MonsterSpawn("goblin-minion", new GridPosition(2, 1), Name: "Goblin Minion 2"),
            new MonsterSpawn("goblin-minion", new GridPosition(2, 2), Name: "Goblin Minion 3"),
            new MonsterSpawn("goblin-warrior", new GridPosition(3, 0), Name: "Goblin Warrior 1"),
            new MonsterSpawn("goblin-warrior", new GridPosition(3, 1), Name: "Goblin Warrior 2"),
            new MonsterSpawn("skeleton", new GridPosition(4, 0), Name: "Skeleton 1"),
            new MonsterSpawn("skeleton", new GridPosition(4, 1), Name: "Skeleton 2"),
        };

        var started = CombatRules.StartCombat(state, this.Content, spawns);
        if (!started.Success)
        {
            throw new InvalidOperationException($"Failed to create horde scenario: {started.Error}");
        }

        return new CombatScenario(
            "horde",
            state,
            started.Combat,
            started.Rng,
            started.Events ?? Array.Empty<CombatEvent>());
    }

    private Character InitializeCaster(Character character, string classId, IReadOnlyList<string> candidateSpellIds)
    {
        var recovered = SpellRules.RecoverSlots(character, this.Content, ProgressionRestKind.LongRest);
        var maxSpellLevel = SpellRules.GetMaxCastableSpellLevel(character, this.Content, classId);
        var prepared = candidateSpellIds
            .Where(id => this.Content.Spells.TryGetValue(id, out var spell) && spell.Level <= maxSpellLevel)
            .ToArray();
        return recovered with
        {
            Spellcasting = recovered.Spellcasting with
            {
                PreparedSpells = prepared,
            },
        };
    }
}

public sealed record CombatScenario(
    string Name,
    GameState GameState,
    CombatState Combat,
    RngState Rng,
    IReadOnlyList<CombatEvent> StartEvents);
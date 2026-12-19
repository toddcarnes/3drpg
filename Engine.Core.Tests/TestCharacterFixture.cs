namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;

public sealed class TestCharacterFixture
{
    private static readonly Lazy<GameContent> LazyContent = new(() =>
    {
        var contentFixture = new TestContentFixture();
        return new JsonContentLoader(contentFixture.ContentRoot).LoadAsync().GetAwaiter().GetResult();
    });

    public GameContent Content => LazyContent.Value;

    public Character CreateLevelOne(
        string classId,
        AbilityScores? abilityScores = null,
        Guid? id = null,
        Guid? ownerId = null,
        string? name = null,
        string backgroundId = "soldier")
        => this.CreateCharacter(classId, 1, abilityScores, id, ownerId, name, backgroundId);

    public Character CreateCharacter(
        string classId,
        int level,
        AbilityScores? abilityScores = null,
        Guid? id = null,
        Guid? ownerId = null,
        string? name = null,
        string backgroundId = "soldier")
    {
        if (level < 1 || level > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        if (!this.Content.Classes.TryGetValue(classId, out var classDefinition))
        {
            throw new ArgumentException($"Unknown class '{classId}'.", nameof(classId));
        }

        var abilities = abilityScores ?? AbilityScores.StandardArray;
        var conModifier = abilities.Modifier(Ability.Constitution);
        var firstBase = classDefinition.HitDie;
        var laterBase = (classDefinition.HitDie / 2) + 1;
        var firstGain = Math.Max(1, firstBase + conModifier);
        var laterGain = Math.Max(1, laterBase + conModifier);
        var maxHp = firstGain + ((level - 1) * laterGain);
        var progression = new ProgressionInputs
        {
            ClassLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [classDefinition.Id] = level },
            HitPointGains = Enumerable.Repeat(firstBase, 1).Concat(Enumerable.Repeat(laterBase, level - 1)).ToArray(),
        };

        return new Character
        {
            Id = id ?? Guid.NewGuid(),
            OwnerId = ownerId ?? Guid.NewGuid(),
            Name = name ?? $"{classDefinition.Name} Level {level}",
            ClassId = classDefinition.Id,
            SpeciesId = "human",
            BackgroundId = backgroundId,
            AbilityScores = abilities,
            Progression = progression,
            CurrentHp = maxHp,
            MaxHp = maxHp,
            Inventory = InventoryState.Empty,
            Spellcasting = SpellcastingState.Empty,
            ProficiencyGrants = this.BuildProficiencyGrants(classDefinition, backgroundId),
        };
    }

    public IEnumerable<(string ClassId, int Level, Character Character)> CreateLevelsOneThroughFiveForAllClasses()
    {
        foreach (var classId in this.Content.Classes.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            for (var level = 1; level <= 5; level++)
            {
                yield return (classId, level, this.CreateCharacter(classId, level));
            }
        }
    }

    private IReadOnlyList<ProficiencyGrant> BuildProficiencyGrants(ClassDefinition classDefinition, string backgroundId)
    {
        var grants = new List<ProficiencyGrant>();
        foreach (var skill in classDefinition.SkillOptions.Take(classDefinition.SkillChoices))
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.Skill, ToSkillId(skill), $"class:{classDefinition.Id}"));
        }

        foreach (var ability in classDefinition.SavingThrowProficiencies)
        {
            grants.Add(new ProficiencyGrant(ProficiencyKind.SavingThrow, ability.ToString(), $"class:{classDefinition.Id}"));
        }

        if (this.Content.Backgrounds.TryGetValue(backgroundId, out var background))
        {
            foreach (var skill in background.SkillProficiencies)
            {
                grants.Add(new ProficiencyGrant(ProficiencyKind.Skill, ToSkillId(skill), $"background:{background.Id}"));
            }
        }

        return grants;
    }

    private static string ToSkillId(string name)
    {
        var match = SkillCatalog.BuiltIn.Values.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
        return match?.Id ?? name.Trim().ToLowerInvariant().Replace(' ', '-');
    }
}

namespace Engine.Core.Domain;

/// <summary>
/// The six ability scores in D&D 5e
/// </summary>
public enum Ability
{
    Strength = 0,
    Dexterity = 1,
    Constitution = 2,
    Intelligence = 3,
    Wisdom = 4,
    Charisma = 5
}

/// <summary>
/// Container for all six ability scores with derived modifiers
/// </summary>
public readonly record struct AbilityScores
{
    public readonly int Strength;
    public readonly int Dexterity;
    public readonly int Constitution;
    public readonly int Intelligence;
    public readonly int Wisdom;
    public readonly int Charisma;

    public AbilityScores(int str, int dex, int con, int intel, int wis, int cha)
    {
        Strength = str;
        Dexterity = dex;
        Constitution = con;
        Intelligence = intel;
        Wisdom = wis;
        Charisma = cha;
    }

    public int this[Ability ability] => ability switch
    {
        Ability.Strength => Strength,
        Ability.Dexterity => Dexterity,
        Ability.Constitution => Constitution,
        Ability.Intelligence => Intelligence,
        Ability.Wisdom => Wisdom,
        Ability.Charisma => Charisma,
        _ => throw new ArgumentOutOfRangeException(nameof(ability))
    };

    public int Modifier(Ability ability) => (this[ability] - 10) / 2;

    public static AbilityScores StandardArray => new(15, 14, 13, 12, 10, 8);
    public static AbilityScores AllTen => new(10, 10, 10, 10, 10, 10);
    public static AbilityScores AllEight => new(8, 8, 8, 8, 8, 8);
}
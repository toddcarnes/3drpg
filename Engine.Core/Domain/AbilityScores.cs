// <copyright file="AbilityScores.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// The six ability scores in D&amp;D 5e.
/// </summary>
public enum Ability
{
    /// <summary>Physical strength.</summary>
    Strength = 0,

    /// <summary>Agility and reflexes.</summary>
    Dexterity = 1,

    /// <summary>Health and stamina.</summary>
    Constitution = 2,

    /// <summary>Reasoning and memory.</summary>
    Intelligence = 3,

    /// <summary>Perception and insight.</summary>
    Wisdom = 4,

    /// <summary>Force of personality.</summary>
    Charisma = 5
}

/// <summary>
/// Container for all six ability scores with derived modifiers.
/// </summary>
public readonly record struct AbilityScores
{
    /// <summary>Strength score.</summary>
    public readonly int Strength;

    /// <summary>Dexterity score.</summary>
    public readonly int Dexterity;

    /// <summary>Constitution score.</summary>
    public readonly int Constitution;

    /// <summary>Intelligence score.</summary>
    public readonly int Intelligence;

    /// <summary>Wisdom score.</summary>
    public readonly int Wisdom;

    /// <summary>Charisma score.</summary>
    public readonly int Charisma;

    /// <summary>
    /// Initializes a new instance of the <see cref="AbilityScores"/> struct.
    /// </summary>
    /// <param name="str">Strength.</param>
    /// <param name="dex">Dexterity.</param>
    /// <param name="con">Constitution.</param>
    /// <param name="intel">Intelligence.</param>
    /// <param name="wis">Wisdom.</param>
    /// <param name="cha">Charisma.</param>
    public AbilityScores(int str, int dex, int con, int intel, int wis, int cha)
    {
        Strength = str;
        Dexterity = dex;
        Constitution = con;
        Intelligence = intel;
        Wisdom = wis;
        Charisma = cha;
    }

    /// <summary>
    /// Gets the ability score by enum.
    /// </summary>
    /// <param name="ability">Ability to get.</param>
    /// <returns>Ability score value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown for invalid ability.</exception>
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

    /// <summary>
    /// Gets the ability modifier for an ability.
    /// </summary>
    /// <param name="ability">Ability to get modifier for.</param>
    /// <returns>Modifier value (score - 10) / 2.</returns>
    public int Modifier(Ability ability) => (int)Math.Floor((this[ability] - 10) / 2.0);

    /// <summary>Standard array (15, 14, 13, 12, 10, 8).</summary>
    public static AbilityScores StandardArray => new(15, 14, 13, 12, 10, 8);

    /// <summary>All abilities at 10.</summary>
    public static AbilityScores AllTen => new(10, 10, 10, 10, 10, 10);

    /// <summary>All abilities at 8.</summary>
    public static AbilityScores AllEight => new(8, 8, 8, 8, 8, 8);
}
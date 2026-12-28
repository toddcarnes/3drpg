// <copyright file="CharacterEffectRules.ClassFeatures.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Class and subclass passive feature derivation integrated with <see cref="CharacterEffectRules"/>.
/// </summary>
public static partial class CharacterEffectRules
{
    private static void ApplyClassFeaturePassiveRules(
        Accumulator acc,
        Character character,
        GameContent content)
    {
        var features = acc.PassiveFeatures;
        bool Has(string id) => features.Contains(id);

        // Barbarian
        if (Has("indomitable-might-18"))
        {
            // Used by SkillRules and saving throw helpers as a Strength floor.
            acc.Advantages.Add("feature:indomitable-might");
        }

        if (Has("primal-champion-20"))
        {
            acc.Advantages.Add("feature:primal-champion");
        }

        // Monk movement scales beyond the level-2 +10 token.
        if (Has("unarmored-movement-2"))
        {
            var monkLevel = GetClassLevel(character, "monk");
            if (monkLevel >= 6)
            {
                acc.SpeedBonus += 5;
            }

            if (monkLevel >= 10)
            {
                acc.SpeedBonus += 5;
            }

            if (monkLevel >= 14)
            {
                acc.SpeedBonus += 5;
            }

            if (monkLevel >= 18)
            {
                acc.SpeedBonus += 5;
            }
        }

        if (Has("self-restoration-10"))
        {
            acc.Advantages.Add("feature:self-restoration");
        }

        if (Has("disciplined-survivor-14"))
        {
            foreach (var ability in Enum.GetValues<Ability>())
            {
                acc.SavingThrowProficiencies.Add(ability);
            }
        }

        // Ranger
        if (Has("roving-6"))
        {
            acc.ClimbSpeedEqualsBaseSpeed = true;
            acc.SwimSpeedEqualsBaseSpeed = true;
        }

        if (Has("second-story-work"))
        {
            acc.ClimbSpeedEqualsBaseSpeed = true;
        }

        // Rogue
        if (Has("slippery-mind-15"))
        {
            acc.SavingThrowProficiencies.Add(Ability.Wisdom);
            acc.SavingThrowProficiencies.Add(Ability.Charisma);
        }

        // Sorcerer
        if (Has("draconic-resilience"))
        {
            acc.MaxHpBonus += 3 * GetClassLevel(character, "sorcerer");
            var rule = new UnarmoredDefenseRule(Ability.Charisma, AllowsShield: false);
            if (!acc.UnarmoredDefenseRules.Contains(rule))
            {
                acc.UnarmoredDefenseRules.Add(rule);
            }
        }

        // Cleric / Paladin / Druid / Warlock condition immunities.
        if (Has("natures-ward"))
        {
            acc.ConditionImmunities.Add("poisoned");
        }

        if (Has("aura-of-courage-10"))
        {
            acc.ConditionImmunities.Add("frightened");
        }

        if (Has("aura-of-devotion"))
        {
            acc.ConditionImmunities.Add("charmed");
        }

        if (Has("fiendish-resilience"))
        {
            // Applied through active effect/resistance updates.
            acc.Advantages.Add("feature:fiendish-resilience");
        }

        // Champion initiative advantage is data-driven, while Remarkable Athlete also boosts Athletics.
        if (Has("remarkable-athlete"))
        {
            acc.Advantages.Add("skill:athletics");
        }

        if (Has("evasion-7"))
        {
            acc.Advantages.Add("feature:evasion");
        }

        if (Has("uncanny-dodge-5"))
        {
            acc.Advantages.Add("feature:uncanny-dodge");
        }

        if (Has("elusive-18"))
        {
            acc.Advantages.Add("feature:elusive");
        }

        if (Has("reliable-talent-7"))
        {
            acc.Advantages.Add("feature:reliable-talent");
        }

        if (Has("radiant-strikes-11"))
        {
            var rule = new WeaponHitBonusRule(
                "radiant-strikes",
                "1d8",
                new[] { DamageType.Radiant },
                OncePerTurn: false,
                TargetMissingHpOnly: false,
                PactWeaponOnly: false,
                WeaponOrBeastOnly: false);
            acc.WeaponHitBonuses.Add(rule);
        }

        if (Has("primal-strike") || Has("elemental-fury-7"))
        {
            // Primal Strike option effects are authored on the selected option; no extra rule required.
        }

        if (Has("powerful-build"))
        {
            acc.Advantages.Add("feature:powerful-build");
        }

        _ = content;
    }

    private static int GetClassLevel(Character character, string classId)
        => character.Progression.ClassLevels.TryGetValue(classId, out var level) ? level : 0;
}

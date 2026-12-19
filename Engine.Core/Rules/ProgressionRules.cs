// <copyright file="ProgressionRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Optional session/mod progression settings.</summary>
/// <param name="MulticlassingEnabled">Whether optional SRD multiclassing is enabled (default off).</param>
/// <param name="MilestoneLeveling">Whether host milestone leveling skips XP threshold requirements.</param>
public sealed record ProgressionSettings(
    bool MulticlassingEnabled = false,
    bool MilestoneLeveling = false)
{
    /// <summary>Gets strict default settings.</summary>
    public static ProgressionSettings Default { get; } = new();
}

/// <summary>How a level-up Hit Point gain is determined.</summary>
public enum HitPointGainMode
{
    /// <summary>Use the fixed SRD average for the class Hit Die.</summary>
    FixedAverage,

    /// <summary>Roll the class Hit Die with deterministic RNG.</summary>
    Rolled,
}

/// <summary>Player choices validated atomically for a single level-up.</summary>
/// <param name="ClassId">Class to advance.</param>
/// <param name="HitPointGainMode">Fixed average or rolled Hit Point gain.</param>
/// <param name="SubclassId">Subclass chosen when the class reaches subclass level.</param>
/// <param name="AbilityScoreIncreases">ASI allocation (+2 one ability or +1/+1 two abilities).</param>
/// <param name="FeatId">Feat chosen for an ASI or feat-granting feature.</param>
/// <param name="FeatAbilityIncrease">Ability increased by a feat that grants an ability increase.</param>
/// <param name="FeatureChoices">Generic feature choice selections gained at this level.</param>
public sealed record LevelUpChoices(
    string ClassId,
    HitPointGainMode HitPointGainMode = HitPointGainMode.FixedAverage,
    string? SubclassId = null,
    IReadOnlyDictionary<Ability, int>? AbilityScoreIncreases = null,
    string? FeatId = null,
    Ability? FeatAbilityIncrease = null,
    IReadOnlyList<string>? FeatureChoices = null);

/// <summary>A feature unlocked by class or subclass level.</summary>
/// <param name="ClassId">Owning class id.</param>
/// <param name="ClassLevel">Class level at which it unlocks.</param>
/// <param name="SubclassId">Subclass id when unlocked from a subclass.</param>
/// <param name="Feature">Feature definition.</param>
public sealed record UnlockedFeature(
    string ClassId,
    int ClassLevel,
    string? SubclassId,
    FeatureDefinition Feature);

/// <summary>Result of a successful atomic level-up.</summary>
/// <param name="Character">Updated character.</param>
/// <param name="Rng">Updated RNG state.</param>
/// <param name="UnlockedFeatures">Features newly unlocked at the gained class level.</param>
public sealed record LevelUpResult(
    Character Character,
    RngState Rng,
    IReadOnlyList<UnlockedFeature> UnlockedFeatures);

/// <summary>Result of awarding experience points.</summary>
/// <param name="Progression">Updated progression inputs.</param>
/// <param name="PendingLevelUps">Number of level-ups available from XP.</param>
public sealed record ExperienceAwardResult(
    ProgressionInputs Progression,
    int PendingLevelUps);

/// <summary>Derived state of a limited-use class feature resource.</summary>
/// <param name="FeatureId">Feature id.</param>
/// <param name="FeatureName">Feature name.</param>
/// <param name="ClassId">Owning class id.</param>
/// <param name="MaxUses">Maximum uses.</param>
/// <param name="UsedUses">Expended uses.</param>
/// <param name="RemainingUses">Remaining uses.</param>
/// <param name="Recharge">Recharge timing token.</param>
public sealed record FeatureResourceState(
    string FeatureId,
    string FeatureName,
    string ClassId,
    int MaxUses,
    int UsedUses,
    int RemainingUses,
    string? Recharge);

/// <summary>Result of expending a feature resource use.</summary>
/// <param name="Character">Updated character.</param>
/// <param name="FeatureId">Feature id.</param>
/// <param name="RemainingUses">Uses remaining after expenditure.</param>
public sealed record FeatureResourceUseResult(
    Character Character,
    string FeatureId,
    int RemainingUses);

/// <summary>Kinds of rest that restore feature resources.</summary>
public enum ProgressionRestKind
{
    /// <summary>Short Rest.</summary>
    ShortRest,

    /// <summary>Long Rest.</summary>
    LongRest,
}

/// <summary>Result of restoring feature resources on a rest.</summary>
/// <param name="Character">Updated character.</param>
/// <param name="RestoredFeatureIds">Feature ids whose uses were restored.</param>
public sealed record RestResourceResult(
    Character Character,
    IReadOnlyList<string> RestoredFeatureIds);

/// <summary>Hit Dice pool for one class.</summary>
/// <param name="ClassId">Class id.</param>
/// <param name="DieSize">Hit Die size.</param>
/// <param name="Total">Total Hit Dice.</param>
/// <param name="Spent">Spent Hit Dice.</param>
public sealed record HitDicePool(
    string ClassId,
    int DieSize,
    int Total,
    int Spent)
{
    /// <summary>Gets available Hit Dice.</summary>
    public int Available => Math.Max(0, this.Total - this.Spent);
}

/// <summary>
/// Pure progression rules: XP, level-up, HP/Hit Dice, feats/ASI, features, and resources (ADR 0013).
/// </summary>
public static class ProgressionRules
{
    private static readonly int[] ExperienceThresholds =
    {
        0, 300, 900, 2700, 6500, 14000, 23000, 34000, 48000, 64000,
        85000, 100000, 120000, 140000, 165000, 195000, 225000, 265000, 305000, 355000,
    };

    private static readonly Dictionary<string, int> ChallengeRatingXp = new(StringComparer.OrdinalIgnoreCase)
    {
        ["0"] = 10,
        ["1/8"] = 25,
        ["1/4"] = 50,
        ["1/2"] = 100,
        ["1"] = 200,
        ["2"] = 450,
        ["3"] = 700,
        ["4"] = 1100,
        ["5"] = 1800,
        ["6"] = 2300,
        ["7"] = 2900,
        ["8"] = 3900,
        ["9"] = 5000,
        ["10"] = 5900,
        ["11"] = 7200,
        ["12"] = 8400,
        ["13"] = 10000,
        ["14"] = 11500,
        ["15"] = 13000,
        ["16"] = 15000,
        ["17"] = 18000,
        ["18"] = 20000,
        ["19"] = 22000,
        ["20"] = 25000,
        ["21"] = 33000,
        ["22"] = 41000,
        ["23"] = 50000,
        ["24"] = 62000,
        ["25"] = 75000,
        ["26"] = 90000,
        ["27"] = 105000,
        ["28"] = 120000,
        ["29"] = 135000,
        ["30"] = 155000,
    };

    /// <summary>Gets the class level cap.</summary>
    public const int MaxCharacterLevel = 20;

    /// <summary>
    /// Gets the SRD XP threshold required for a character level (1-20).
    /// </summary>
    /// <param name="level">Character level.</param>
    /// <returns>Required XP.</returns>
    public static int GetXpThreshold(int level)
    {
        if (level < 1 || level > MaxCharacterLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), "Level must be between 1 and 20.");
        }

        return ExperienceThresholds[level - 1];
    }

    /// <summary>
    /// Gets the character level corresponding to an XP total.
    /// </summary>
    /// <param name="experiencePoints">Accumulated XP.</param>
    /// <returns>Level from 1 to 20.</returns>
    public static int GetLevelForExperience(int experiencePoints)
    {
        if (experiencePoints < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(experiencePoints), "Experience cannot be negative.");
        }

        var level = 1;
        for (var i = 1; i < ExperienceThresholds.Length; i++)
        {
            if (experiencePoints >= ExperienceThresholds[i])
            {
                level = i + 1;
            }
        }

        return level;
    }

    /// <summary>
    /// Gets the SRD XP award for a monster challenge rating.
    /// </summary>
    /// <param name="challengeRating">Challenge rating string (0, 1/8, 1/4, 1/2, 1-30).</param>
    /// <returns>XP award.</returns>
    public static int GetExperienceForChallengeRating(string challengeRating)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(challengeRating);
        if (!ChallengeRatingXp.TryGetValue(challengeRating.Trim(), out var xp))
        {
            throw new ArgumentException($"Unknown challenge rating '{challengeRating}'.", nameof(challengeRating));
        }

        return xp;
    }

    /// <summary>
    /// Splits XP equally as integers among active recipients.
    /// </summary>
    /// <param name="totalXp">Total XP to split.</param>
    /// <param name="recipientCount">Number of active recipients.</param>
    /// <returns>Integer XP per recipient (remainder is not assigned).</returns>
    public static int SplitExperience(int totalXp, int recipientCount)
    {
        if (totalXp < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalXp), "XP cannot be negative.");
        }

        if (recipientCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(recipientCount), "At least one recipient is required.");
        }

        return totalXp / recipientCount;
    }

    /// <summary>
    /// Awards XP to a character progression state and reports pending level-ups.
    /// </summary>
    /// <param name="progression">Current progression inputs.</param>
    /// <param name="amount">XP amount to award.</param>
    /// <returns>Updated progression and pending level-up count.</returns>
    public static ExperienceAwardResult AwardExperience(ProgressionInputs progression, int amount)
    {
        ArgumentNullException.ThrowIfNull(progression);
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "XP amount cannot be negative.");
        }

        var updated = progression with { ExperiencePoints = progression.ExperiencePoints + amount };
        return new ExperienceAwardResult(updated, GetPendingLevelUps(updated));
    }

    /// <summary>
    /// Gets the number of pending level-ups available from accumulated XP.
    /// </summary>
    /// <param name="progression">Progression inputs.</param>
    /// <param name="settings">Optional progression settings.</param>
    /// <returns>Pending level-up count.</returns>
    public static int GetPendingLevelUps(ProgressionInputs progression, ProgressionSettings? settings = null)
    {
        ArgumentNullException.ThrowIfNull(progression);
        _ = settings;
        var target = GetLevelForExperience(progression.ExperiencePoints);
        return Math.Max(0, Math.Min(MaxCharacterLevel, target) - progression.TotalLevel);
    }

    /// <summary>
    /// Validates an ability-score improvement allocation against SRD ASI rules.
    /// </summary>
    /// <param name="current">Current ability scores.</param>
    /// <param name="increases">Requested ability increases.</param>
    /// <param name="cap">Maximum allowed score after increases.</param>
    /// <returns>Validation errors; empty when valid.</returns>
    public static IReadOnlyList<string> ValidateAbilityScoreImprovement(
        AbilityScores current,
        IReadOnlyDictionary<Ability, int> increases,
        int cap = 20)
    {
        ArgumentNullException.ThrowIfNull(increases);
        var errors = new List<string>();
        if (increases.Any(kvp => kvp.Value < 0))
        {
            errors.Add("Ability score increases cannot be negative.");
        }

        var total = increases.Values.Sum();
        if (total != 2)
        {
            errors.Add("Ability Score Improvement must allocate exactly 2 points.");
        }

        if (increases.Any(kvp => kvp.Value > 2))
        {
            errors.Add("A single ability cannot increase by more than 2.");
        }

        if (total == 2 && increases.Count == 2 && increases.Values.Any(v => v != 1))
        {
            errors.Add("Split Ability Score Improvement must be +1 to two abilities.");
        }

        foreach (var kvp in increases.Where(kvp => kvp.Value > 0))
        {
            if (current[kvp.Key] + kvp.Value > cap)
            {
                errors.Add($"Ability {kvp.Key} cannot exceed {cap}.");
            }
        }

        return errors;
    }

    /// <summary>
    /// Gets all feats the character currently qualifies for.
    /// </summary>
    /// <param name="character">Character to check.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="category">Optional category filter.</param>
    /// <returns>Eligible feats.</returns>
    public static IReadOnlyList<FeatDefinition> GetEligibleFeats(
        Character character,
        GameContent content,
        FeatCategory? category = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        return content.Feats.Values
            .Where(feat => category is null || feat.Category == category.Value)
            .Where(feat => GetFeatPrerequisiteErrors(character, content, feat).Count == 0)
            .ToArray();
    }

    /// <summary>
    /// Validates feat category, prerequisites, and repeatability for a character.
    /// </summary>
    /// <param name="character">Character taking the feat.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="feat">Feat definition.</param>
    /// <param name="existingFeatIds">Optional existing feat ids overriding character feat list.</param>
    /// <returns>Validation errors; empty when eligible.</returns>
    public static IReadOnlyList<string> GetFeatPrerequisiteErrors(
        Character character,
        GameContent content,
        FeatDefinition feat,
        IEnumerable<string>? existingFeatIds = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(feat);
        var errors = new List<string>();
        var existing = (existingFeatIds ?? character.Progression.FeatIds).ToList();
        if (!feat.Repeatable && existing.Contains(feat.Id, StringComparer.OrdinalIgnoreCase))
        {
            errors.Add($"Feat '{feat.Id}' is not repeatable.");
        }

        if (feat.Prerequisites.Level is { } minLevel && character.Level < minLevel)
        {
            errors.Add($"Feat '{feat.Id}' requires level {minLevel}.");
        }

        if (feat.Prerequisites.Abilities is not null)
        {
            foreach (var requirement in feat.Prerequisites.Abilities)
            {
                if (character.AbilityScores[requirement.Key] < requirement.Value)
                {
                    errors.Add($"Feat '{feat.Id}' requires {requirement.Key} {requirement.Value}.");
                }
            }
        }

        if (feat.Prerequisites.AbilityChoices is { Count: > 0 } choices &&
            feat.Prerequisites.AbilityChoiceMinimum is { } minimum &&
            !choices.Any(ability => character.AbilityScores[ability] >= minimum))
        {
            errors.Add($"Feat '{feat.Id}' requires one of {string.Join(", ", choices)} at least {minimum}.");
        }

        if (feat.Prerequisites.Features is not null)
        {
            var unlocked = GetUnlockedFeatures(character, content);
            foreach (var required in feat.Prerequisites.Features)
            {
                var satisfied = unlocked.Any(u =>
                    string.Equals(u.Feature.Id, required, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(u.Feature.Name, required, StringComparison.OrdinalIgnoreCase)
                    || (u.Feature.Mechanics?.Effects?.Contains(required, StringComparer.OrdinalIgnoreCase) == true));
                if (!satisfied)
                {
                    errors.Add($"Feat '{feat.Id}' requires feature '{required}'.");
                }
            }
        }

        if (feat.Prerequisites.RequiresSpellcasting)
        {
            var hasSpellcastingClass = character.Progression.ClassLevels
                .Where(kvp => kvp.Value > 0)
                .Any(kvp => content.Classes.TryGetValue(kvp.Key, out var classDefinition) && classDefinition.Spellcasting is not null);
            if (!hasSpellcastingClass)
            {
                errors.Add($"Feat '{feat.Id}' requires the Spellcasting feature.");
            }
        }

        return errors;
    }

    /// <summary>
    /// Calculates maximum Hit Points from recorded base HP gains and current Constitution.
    /// </summary>
    /// <param name="progression">Progression inputs.</param>
    /// <param name="abilities">Current ability scores.</param>
    /// <returns>Maximum Hit Points.</returns>
    public static int CalculateMaxHp(ProgressionInputs progression, AbilityScores abilities)
    {
        ArgumentNullException.ThrowIfNull(progression);
        if (progression.TotalLevel == 0)
        {
            return 0;
        }

        if (progression.HitPointGains.Count != progression.TotalLevel)
        {
            throw new InvalidOperationException("HitPointGains must contain one base gain per character level.");
        }

        var conModifier = abilities.Modifier(Ability.Constitution);
        return progression.HitPointGains.Sum(gain => Math.Max(1, gain + conModifier));
    }

    /// <summary>
    /// Recalculates maximum HP after Constitution changes, preserving damage taken.
    /// </summary>
    /// <param name="character">Character to recalculate.</param>
    /// <returns>Updated character with recalculated HP.</returns>
    public static Character RecalculateMaxHp(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var newMax = CalculateMaxHp(character.Progression, character.AbilityScores);
        var delta = newMax - character.MaxHp;
        var newCurrent = Math.Min(newMax, character.CurrentHp + Math.Max(0, delta));
        return character with { MaxHp = newMax, CurrentHp = Math.Max(0, newCurrent) };
    }

    /// <summary>
    /// Gets Hit Dice pools by class.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Hit Dice pools.</returns>
    public static IReadOnlyList<HitDicePool> GetHitDice(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var pools = new List<HitDicePool>();
        foreach (var kvp in character.Progression.ClassLevels.OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (!content.Classes.TryGetValue(kvp.Key, out var classDefinition))
            {
                throw new InvalidOperationException($"Unknown class id '{kvp.Key}'.");
            }

            var spent = character.Progression.HitDiceSpent.TryGetValue(classDefinition.Id, out var amount) ? amount : 0;
            pools.Add(new HitDicePool(classDefinition.Id, classDefinition.HitDie, kvp.Value, spent));
        }

        return pools;
    }

    /// <summary>
    /// Gets all class and subclass features unlocked by the character's current levels.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Unlocked features.</returns>
    public static IReadOnlyList<UnlockedFeature> GetUnlockedFeatures(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var unlocked = new List<UnlockedFeature>();
        foreach (var kvp in character.Progression.ClassLevels.OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (!content.Classes.TryGetValue(kvp.Key, out var classDefinition))
            {
                throw new InvalidOperationException($"Unknown class id '{kvp.Key}'.");
            }

            for (var level = 1; level <= kvp.Value; level++)
            {
                if (classDefinition.LevelFeatures.TryGetValue(level, out var levelFeatures))
                {
                    unlocked.AddRange(levelFeatures.Features.Select(feature => new UnlockedFeature(classDefinition.Id, level, null, feature)));
                }

                if (character.Progression.SubclassByClass.TryGetValue(classDefinition.Id, out var subclassId) &&
                    classDefinition.Subclasses?.FirstOrDefault(s => string.Equals(s.Id, subclassId, StringComparison.OrdinalIgnoreCase)) is { } subclass &&
                    subclass.LevelFeatures.TryGetValue(level, out var subclassFeatures))
                {
                    unlocked.AddRange(subclassFeatures.Features.Select(feature => new UnlockedFeature(classDefinition.Id, level, subclass.Id, feature)));
                }
            }
        }

        return unlocked;
    }

    /// <summary>
    /// Gets current states of all limited-use class feature resources.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Feature resource states.</returns>
    public static IReadOnlyList<FeatureResourceState> GetFeatureResourceStates(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var states = new List<FeatureResourceState>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var unlocked in GetUnlockedFeatures(character, content))
        {
            var featureId = unlocked.Feature.Id;
            if (!seen.Add(featureId))
            {
                continue;
            }

            var max = GetFeatureResourceMaximum(character, unlocked.Feature);
            if (max is null)
            {
                continue;
            }

            var used = Math.Clamp(character.Progression.FeatureResourceUses.TryGetValue(featureId, out var value) ? value : 0, 0, max.Value);
            states.Add(new FeatureResourceState(
                featureId,
                unlocked.Feature.Name,
                unlocked.ClassId,
                max.Value,
                used,
                max.Value - used,
                unlocked.Feature.Mechanics?.Recharge));
        }

        return states;
    }

    /// <summary>
    /// Gets the maximum uses for a feature based on static uses or structured resource expression.
    /// </summary>
    /// <param name="character">Character to evaluate against.</param>
    /// <param name="feature">Feature definition.</param>
    /// <returns>Maximum uses, or null when unlimited/passive.</returns>
    public static int? GetFeatureResourceMaximum(Character character, FeatureDefinition feature)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(feature);
        var mechanics = feature.Mechanics;
        if (mechanics is null)
        {
            return null;
        }

        if (mechanics.Uses is { } staticUses)
        {
            return Math.Max(0, staticUses);
        }

        if (string.IsNullOrWhiteSpace(mechanics.Resource))
        {
            return null;
        }

        var expression = mechanics.Resource.Trim();
        if (expression.StartsWith("uses=", StringComparison.OrdinalIgnoreCase))
        {
            expression = expression["uses=".Length..].Trim();
        }

        if (int.TryParse(expression, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return Math.Max(0, parsed);
        }

        if (expression.Contains("proficiency bonus", StringComparison.OrdinalIgnoreCase))
        {
            return ProficiencyBonus.ForLevel(character.Level);
        }

        foreach (var ability in Enum.GetValues<Ability>())
        {
            if (expression.Contains(ability.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return Math.Max(1, character.AbilityScores.Modifier(ability));
            }
        }

        return null;
    }

    /// <summary>
    /// Expends one use of a limited-use feature resource.
    /// </summary>
    /// <param name="character">Current character.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="featureId">Feature id.</param>
    /// <returns>Updated character and remaining uses.</returns>
    public static FeatureResourceUseResult UseFeatureResource(Character character, GameContent content, string featureId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var state = GetFeatureResourceStates(character, content)
            .FirstOrDefault(s => string.Equals(s.FeatureId, featureId, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Feature '{featureId}' is unknown or has no limited uses.");
        if (state.RemainingUses <= 0)
        {
            throw new InvalidOperationException($"Feature '{featureId}' has no uses remaining.");
        }

        var uses = new Dictionary<string, int>(character.Progression.FeatureResourceUses, StringComparer.OrdinalIgnoreCase)
        {
            [state.FeatureId] = state.UsedUses + 1,
        };
        var updated = character with
        {
            Progression = character.Progression with { FeatureResourceUses = uses },
        };
        return new FeatureResourceUseResult(updated, state.FeatureId, state.RemainingUses - 1);
    }

    /// <summary>
    /// Restores feature resources whose recharge matches the rest kind.
    /// </summary>
    /// <param name="character">Current character.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="restKind">Short or Long Rest.</param>
    /// <returns>Updated character and restored feature ids.</returns>
    public static RestResourceResult RestoreFeatureResources(
        Character character,
        GameContent content,
        ProgressionRestKind restKind)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var restored = new List<string>();
        var uses = new Dictionary<string, int>(character.Progression.FeatureResourceUses, StringComparer.OrdinalIgnoreCase);
        foreach (var state in GetFeatureResourceStates(character, content))
        {
            if (state.UsedUses <= 0 || string.IsNullOrWhiteSpace(state.Recharge))
            {
                continue;
            }

            var recharge = state.Recharge;
            var matches = restKind switch
            {
                ProgressionRestKind.ShortRest => recharge.Contains("short", StringComparison.OrdinalIgnoreCase),
                ProgressionRestKind.LongRest => recharge.Contains("long", StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
            if (matches)
            {
                uses[state.FeatureId] = 0;
                restored.Add(state.FeatureId);
            }
        }

        var updated = character with
        {
            Progression = character.Progression with { FeatureResourceUses = uses },
        };
        return new RestResourceResult(updated, restored);
    }

    /// <summary>
    /// Gets nonzero spell slots for one class at the character's current level in that class.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Class id.</param>
    /// <returns>Spell slots by spell level.</returns>
    public static IReadOnlyDictionary<int, int> GetClassSpellSlots(Character character, GameContent content, string classId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        if (!content.Classes.TryGetValue(classId, out var classDefinition) ||
            classDefinition.Spellcasting is null ||
            !character.Progression.ClassLevels.TryGetValue(classDefinition.Id, out var classLevel) ||
            !classDefinition.Spellcasting.SpellSlotsByLevel.TryGetValue(classLevel, out var slots))
        {
            return new Dictionary<int, int>();
        }

        return slots.Where(kvp => kvp.Value > 0).ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
    }

    /// <summary>
    /// Performs one atomic, validated level-up transaction.
    /// </summary>
    /// <param name="character">Current character.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="choices">Player level-up choices.</param>
    /// <param name="rng">Deterministic RNG state for rolled HP.</param>
    /// <param name="settings">Optional progression settings.</param>
    /// <param name="inCombat">Whether combat is active; leveling is blocked during combat.</param>
    /// <returns>Updated character, RNG, and unlocked features.</returns>
    public static LevelUpResult LevelUp(
        Character character,
        GameContent content,
        LevelUpChoices choices,
        RngState rng,
        ProgressionSettings? settings = null,
        bool inCombat = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(choices);
        settings ??= ProgressionSettings.Default;
        if (inCombat)
        {
            throw new InvalidOperationException("Cannot level up during combat.");
        }

        if (character.CurrentHp <= 0)
        {
            throw new InvalidOperationException("Cannot level up a dead or unconscious character.");
        }

        var totalLevel = character.Level;
        if (totalLevel >= MaxCharacterLevel)
        {
            throw new InvalidOperationException("Character has reached maximum level 20.");
        }

        var classDefinition = ResolveClass(content, choices.ClassId);
        var existingClasses = character.Progression.ClassLevels;
        var isNewClass = !existingClasses.ContainsKey(classDefinition.Id);
        if (isNewClass && existingClasses.Count > 0)
        {
            if (!settings.MulticlassingEnabled)
            {
                throw new InvalidOperationException("Multiclassing is disabled.");
            }

            if (character.AbilityScores[classDefinition.PrimaryAbility] < 13)
            {
                throw new InvalidOperationException($"Multiclassing into {classDefinition.Name} requires {classDefinition.PrimaryAbility} 13.");
            }
        }
        else if (!isNewClass && existingClasses.Count > 1 && !settings.MulticlassingEnabled)
        {
            throw new InvalidOperationException("Multiclassing is disabled.");
        }

        var newTotalLevel = totalLevel + 1;
        if (!settings.MilestoneLeveling && character.Progression.ExperiencePoints < GetXpThreshold(newTotalLevel))
        {
            throw new InvalidOperationException($"Insufficient XP for level {newTotalLevel}.");
        }

        var currentClassLevel = existingClasses.TryGetValue(classDefinition.Id, out var current) ? current : 0;
        var targetClassLevel = currentClassLevel + 1;

        var subclassSelection = ValidateSubclassSelection(character, classDefinition, targetClassLevel, choices.SubclassId);
        var levelFeatures = classDefinition.LevelFeatures.TryGetValue(targetClassLevel, out var lf)
            ? lf.Features
            : Array.Empty<FeatureDefinition>();
        var asiFeature = levelFeatures.FirstOrDefault(IsAsiFeature);
        var featChoiceFeature = levelFeatures.FirstOrDefault(IsFeatChoiceFeature);

        var previewClassLevels = new Dictionary<string, int>(existingClasses, StringComparer.OrdinalIgnoreCase)
        {
            [classDefinition.Id] = targetClassLevel,
        };
        var previewSubclasses = new Dictionary<string, string>(character.Progression.SubclassByClass, StringComparer.OrdinalIgnoreCase);
        if (subclassSelection is not null)
        {
            previewSubclasses[classDefinition.Id] = subclassSelection;
        }

        var previewCharacter = character with
        {
            Progression = character.Progression with
            {
                ClassLevels = previewClassLevels,
                SubclassByClass = previewSubclasses,
            },
        };

        var selectedFeat = ValidateFeatSelection(
            previewCharacter,
            content,
            choices,
            asiFeature,
            featChoiceFeature);
        ValidateGenericFeatureChoices(character, content, levelFeatures, choices.FeatureChoices);

        var updatedAbilities = character.AbilityScores;
        var newAbilitiesIncreases = character.Progression.AbilityScoreIncreases.ToList();
        if (choices.AbilityScoreIncreases is not null)
        {
            if (asiFeature is null)
            {
                throw new InvalidOperationException("Ability Score Improvement is not available at this level.");
            }

            var asiErrors = ValidateAbilityScoreImprovement(updatedAbilities, choices.AbilityScoreIncreases, 20);
            if (asiErrors.Count > 0)
            {
                throw new InvalidOperationException(string.Join(" ", asiErrors));
            }

            foreach (var kvp in choices.AbilityScoreIncreases.Where(kvp => kvp.Value > 0))
            {
                updatedAbilities = ApplyAbilityIncrease(updatedAbilities, kvp.Key, kvp.Value);
                newAbilitiesIncreases.Add(new AbilityScoreIncrease(kvp.Key, kvp.Value, asiFeature!.Id));
            }
        }

        var existingFeats = character.Progression.FeatIds.ToList();
        if (selectedFeat is not null)
        {
            updatedAbilities = ApplyFeatAbilityIncrease(
                updatedAbilities,
                choices,
                selectedFeat,
                newAbilitiesIncreases);
            existingFeats.Add(selectedFeat.Id);
        }

        var baseGain = ResolveHitPointBaseGain(classDefinition.HitDie, choices.HitPointGainMode, ref rng);
        if (character.Progression.HitPointGains.Count != character.Level)
        {
            throw new InvalidOperationException("HitPointGains must contain one base gain per existing character level.");
        }

        var newGains = character.Progression.HitPointGains.Append(baseGain).ToArray();
        var newClassLevels = new Dictionary<string, int>(existingClasses, StringComparer.OrdinalIgnoreCase)
        {
            [classDefinition.Id] = targetClassLevel,
        };
        var newSubclasses = new Dictionary<string, string>(character.Progression.SubclassByClass, StringComparer.OrdinalIgnoreCase);
        if (subclassSelection is not null)
        {
            newSubclasses[classDefinition.Id] = subclassSelection;
        }

        var featureChoices = character.Progression.FeatureChoices.ToList();
        if (choices.FeatureChoices is not null)
        {
            featureChoices.AddRange(choices.FeatureChoices);
        }

        var newProgression = character.Progression with
        {
            ClassLevels = newClassLevels,
            SubclassByClass = newSubclasses,
            FeatIds = existingFeats,
            HitPointGains = newGains,
            FeatureChoices = featureChoices,
            AbilityScoreIncreases = newAbilitiesIncreases,
        };
        var newMaxHp = CalculateMaxHp(newProgression, updatedAbilities);
        var hpDelta = newMaxHp - character.MaxHp;
        var newCurrentHp = Math.Min(newMaxHp, character.CurrentHp + Math.Max(0, hpDelta));
        var updatedCharacter = character with
        {
            AbilityScores = updatedAbilities,
            Progression = newProgression,
            MaxHp = newMaxHp,
            CurrentHp = Math.Max(0, newCurrentHp),
        };

        var unlocked = new List<UnlockedFeature>();
        if (classDefinition.LevelFeatures.TryGetValue(targetClassLevel, out var gained))
        {
            unlocked.AddRange(gained.Features.Select(feature => new UnlockedFeature(classDefinition.Id, targetClassLevel, null, feature)));
        }

        if (newSubclasses.TryGetValue(classDefinition.Id, out var chosenSubclassId) &&
            classDefinition.Subclasses?.FirstOrDefault(s => string.Equals(s.Id, chosenSubclassId, StringComparison.OrdinalIgnoreCase)) is { } subclass &&
            subclass.LevelFeatures.TryGetValue(targetClassLevel, out var subclassLevel))
        {
            unlocked.AddRange(subclassLevel.Features.Select(feature => new UnlockedFeature(classDefinition.Id, targetClassLevel, subclass.Id, feature)));
        }

        return new LevelUpResult(updatedCharacter, rng, unlocked);
    }

    private static ClassDefinition ResolveClass(GameContent content, string classId)
    {
        if (string.IsNullOrWhiteSpace(classId) || !content.Classes.TryGetValue(classId, out var classDefinition))
        {
            throw new InvalidOperationException($"Unknown class id '{classId}'.");
        }

        return classDefinition;
    }

    private static string? ValidateSubclassSelection(
        Character character,
        ClassDefinition classDefinition,
        int targetClassLevel,
        string? requestedSubclassId)
    {
        if (classDefinition.Subclasses is not { Count: > 0 } subclasses)
        {
            if (!string.IsNullOrWhiteSpace(requestedSubclassId))
            {
                throw new InvalidOperationException($"Class '{classDefinition.Id}' has no subclasses.");
            }

            return null;
        }

        var availableAt = subclasses.Min(s => s.AvailableAtLevel);
        var hasExisting = character.Progression.SubclassByClass.TryGetValue(classDefinition.Id, out var existingId);
        if (targetClassLevel >= availableAt)
        {
            if (hasExisting)
            {
                if (!string.IsNullOrWhiteSpace(requestedSubclassId) &&
                    !string.Equals(existingId, requestedSubclassId, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Subclass is already set to '{existingId}'.");
                }

                return null;
            }

            if (string.IsNullOrWhiteSpace(requestedSubclassId))
            {
                throw new InvalidOperationException($"Subclass selection is required at {classDefinition.Name} level {targetClassLevel}.");
            }

            var match = subclasses.FirstOrDefault(s => string.Equals(s.Id, requestedSubclassId, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Unknown subclass '{requestedSubclassId}' for class '{classDefinition.Id}'.");
            return match.Id;
        }

        if (!string.IsNullOrWhiteSpace(requestedSubclassId))
        {
            throw new InvalidOperationException($"Subclass cannot be selected before {classDefinition.Name} level {availableAt}.");
        }

        return null;
    }

    private static FeatDefinition? ValidateFeatSelection(
        Character character,
        GameContent content,
        LevelUpChoices choices,
        FeatureDefinition? asiFeature,
        FeatureDefinition? featChoiceFeature)
    {
        if (asiFeature is not null && choices.AbilityScoreIncreases is not null && !string.IsNullOrWhiteSpace(choices.FeatId))
        {
            throw new InvalidOperationException("Choose either Ability Score Improvement or a feat, not both.");
        }

        if (asiFeature is not null && choices.AbilityScoreIncreases is null && string.IsNullOrWhiteSpace(choices.FeatId))
        {
            throw new InvalidOperationException("Ability Score Improvement requires either ability score increases or a feat.");
        }

        if (featChoiceFeature is not null && string.IsNullOrWhiteSpace(choices.FeatId))
        {
            throw new InvalidOperationException($"Feature '{featChoiceFeature.Name}' requires a feat choice.");
        }

        if (string.IsNullOrWhiteSpace(choices.FeatId))
        {
            if (choices.AbilityScoreIncreases is not null && asiFeature is not null)
            {
                return null;
            }

            if (choices.FeatAbilityIncrease is not null)
            {
                throw new InvalidOperationException("FeatAbilityIncrease requires a selected feat.");
            }

            return null;
        }

        if (asiFeature is null && featChoiceFeature is null)
        {
            throw new InvalidOperationException("No feat choice is available at this level.");
        }

        if (!content.Feats.TryGetValue(choices.FeatId, out var feat))
        {
            throw new InvalidOperationException($"Unknown feat id '{choices.FeatId}'.");
        }

        FeatCategory? requiredCategory = null;
        if (featChoiceFeature is not null && IsFightingStyleFeature(featChoiceFeature))
        {
            requiredCategory = FeatCategory.FightingStyle;
        }
        else if (featChoiceFeature is not null && IsEpicBoonFeature(featChoiceFeature))
        {
            requiredCategory = FeatCategory.EpicBoon;
        }

        if (requiredCategory is not null && feat.Category != requiredCategory.Value)
        {
            throw new InvalidOperationException($"Feature '{featChoiceFeature!.Name}' requires a {requiredCategory.Value} feat.");
        }

        var errors = GetFeatPrerequisiteErrors(character, content, feat);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", errors));
        }

        return feat;
    }

    private static AbilityScores ApplyFeatAbilityIncrease(
        AbilityScores abilities,
        LevelUpChoices choices,
        FeatDefinition feat,
        List<AbilityScoreIncrease> increases)
    {
        var effect = feat.Benefits
            .SelectMany(b => b.Mechanics?.Effects ?? Array.Empty<string>())
            .FirstOrDefault(e => e.StartsWith("ability-score-increase:+", StringComparison.OrdinalIgnoreCase) &&
                                 e.Contains(":cap", StringComparison.OrdinalIgnoreCase) &&
                                 !e.Contains("-or+", StringComparison.OrdinalIgnoreCase));
        if (effect is null)
        {
            if (choices.FeatAbilityIncrease is not null)
            {
                throw new InvalidOperationException($"Feat '{feat.Id}' does not grant an ability score increase.");
            }

            return abilities;
        }

        var parts = effect.Split(':');
        if (parts.Length < 3 ||
            !int.TryParse(parts[1][1..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var amount) ||
            !int.TryParse(parts[2]["cap".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var cap))
        {
            return abilities;
        }

        var ability = choices.FeatAbilityIncrease
            ?? throw new InvalidOperationException($"Feat '{feat.Id}' requires choosing which ability to increase.");
        if (abilities[ability] + amount > cap)
        {
            throw new InvalidOperationException($"Ability {ability} cannot exceed {cap}.");
        }

        increases.Add(new AbilityScoreIncrease(ability, amount, $"feat:{feat.Id}"));
        return ApplyAbilityIncrease(abilities, ability, amount);
    }

    private static void ValidateGenericFeatureChoices(
        Character character,
        GameContent content,
        IReadOnlyList<FeatureDefinition> levelFeatures,
        IReadOnlyList<string>? featureChoices)
    {
        foreach (var feature in levelFeatures)
        {
            var mechanics = feature.Mechanics;
            if (mechanics is null || mechanics.Kind.Equals("subclass", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (mechanics.RequiresChoice &&
                string.Equals(mechanics.ChoiceKind, "skill-proficiency", StringComparison.OrdinalIgnoreCase) &&
                (featureChoices is null || featureChoices.Count == 0))
            {
                throw new InvalidOperationException($"Feature '{feature.Name}' requires skill proficiency choices.");
            }
        }

        if (featureChoices is null)
        {
            return;
        }

        if (featureChoices.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidOperationException("Feature choices cannot be null or empty.");
        }

        if (featureChoices.Distinct(StringComparer.OrdinalIgnoreCase).Count() != featureChoices.Count)
        {
            throw new InvalidOperationException("Feature choices cannot contain duplicates.");
        }

        foreach (var feature in levelFeatures)
        {
            if (string.Equals(feature.Mechanics?.ChoiceKind, "skill-proficiency", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var choice in featureChoices)
                {
                    if (!content.Skills.ContainsKey(choice) && !SkillCatalog.BuiltIn.ContainsKey(choice))
                    {
                        throw new InvalidOperationException($"Unknown skill choice '{choice}'.");
                    }
                }
            }
        }

        _ = character;
    }

    private static int ResolveHitPointBaseGain(int hitDie, HitPointGainMode mode, ref RngState rng)
    {
        if (mode == HitPointGainMode.Rolled)
        {
            var (value, next) = rng.NextDie(hitDie);
            rng = next;
            return value;
        }

        return (hitDie / 2) + 1;
    }

    private static AbilityScores ApplyAbilityIncrease(AbilityScores abilities, Ability ability, int amount)
    {
        var newValue = abilities[ability] + amount;
        return ability switch
        {
            Ability.Strength => new AbilityScores(newValue, abilities.Dexterity, abilities.Constitution, abilities.Intelligence, abilities.Wisdom, abilities.Charisma),
            Ability.Dexterity => new AbilityScores(abilities.Strength, newValue, abilities.Constitution, abilities.Intelligence, abilities.Wisdom, abilities.Charisma),
            Ability.Constitution => new AbilityScores(abilities.Strength, abilities.Dexterity, newValue, abilities.Intelligence, abilities.Wisdom, abilities.Charisma),
            Ability.Intelligence => new AbilityScores(abilities.Strength, abilities.Dexterity, abilities.Constitution, newValue, abilities.Wisdom, abilities.Charisma),
            Ability.Wisdom => new AbilityScores(abilities.Strength, abilities.Dexterity, abilities.Constitution, abilities.Intelligence, newValue, abilities.Charisma),
            Ability.Charisma => new AbilityScores(abilities.Strength, abilities.Dexterity, abilities.Constitution, abilities.Intelligence, abilities.Wisdom, newValue),
            _ => throw new ArgumentOutOfRangeException(nameof(ability)),
        };
    }

    private static bool IsAsiFeature(FeatureDefinition feature)
        => feature.Id.StartsWith("ability-score-improvement", StringComparison.OrdinalIgnoreCase)
            || string.Equals(feature.Name, "Ability Score Improvement", StringComparison.OrdinalIgnoreCase);

    private static bool IsFeatChoiceFeature(FeatureDefinition feature)
        => !IsAsiFeature(feature) && (IsEpicBoonFeature(feature) || IsFightingStyleFeature(feature));

    private static bool IsEpicBoonFeature(FeatureDefinition feature)
        => feature.Id.StartsWith("epic-boon", StringComparison.OrdinalIgnoreCase)
            || string.Equals(feature.Name, "Epic Boon", StringComparison.OrdinalIgnoreCase);

    private static bool IsFightingStyleFeature(FeatureDefinition feature)
        => feature.Mechanics?.Effects?.Contains("fighting-style", StringComparer.OrdinalIgnoreCase) == true
            || string.Equals(feature.Name, "Fighting Style", StringComparison.OrdinalIgnoreCase);
}

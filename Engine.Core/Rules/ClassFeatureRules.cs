// <copyright file="ClassFeatureRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using DurationType = Engine.Core.Domain.DurationType;

/// <summary>Player-facing descriptor for an activatable class or subclass feature.</summary>
/// <param name="Id">Feature id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Feature description.</param>
/// <param name="Activation">Activation token (action, bonus-action, reaction, free).</param>
/// <param name="Recharge">Recharge token.</param>
/// <param name="ResourceKey">Tracked resource key, or null when unlimited.</param>
/// <param name="RemainingUses">Remaining uses when tracked.</param>
/// <param name="MaxUses">Maximum uses when tracked.</param>
/// <param name="OptionIds">Selectable mode/option ids.</param>
/// <param name="RequiresTarget">Whether activation expects a target.</param>
/// <param name="CombatOnly">Whether activation is only valid in combat.</param>
public sealed record ClassFeatureActionSummary(
    string Id,
    string Name,
    string Description,
    string Activation,
    string? Recharge,
    string? ResourceKey,
    int? RemainingUses,
    int? MaxUses,
    IReadOnlyList<string> OptionIds,
    bool RequiresTarget,
    bool CombatOnly);

/// <summary>Use Magic Device Spell Scroll rules.</summary>
/// <param name="Allowed">Whether the character can use the scroll.</param>
/// <param name="RequiresArcanaCheck">Whether an Intelligence (Arcana) check is required.</param>
/// <param name="Dc">Arcana DC when a check is required.</param>
/// <param name="Ability">Casting ability used for the spell.</param>
/// <param name="DestroysOnFailure">Whether a failed check destroys the scroll.</param>
public sealed record ScrollUseRule(
    bool Allowed,
    bool RequiresArcanaCheck,
    int Dc,
    Ability Ability,
    bool DestroysOnFailure);

/// <summary>Input payload for activating a class or subclass feature.</summary>
/// <param name="FeatureId">Feature id.</param>
/// <param name="TargetId">Optional single target character/combatant id.</param>
/// <param name="TargetIds">Optional multiple target ids.</param>
/// <param name="OptionId">Optional mode/option id.</param>
/// <param name="SpellId">Optional spell id (Divine Intervention, Favored Enemy, etc.).</param>
/// <param name="ItemId">Optional item/entry id (Fast Hands, Use Magic Device, etc.).</param>
/// <param name="DamageType">Optional damage type selection.</param>
/// <param name="Ability">Optional ability selection.</param>
/// <param name="Amount">Optional numeric amount/points.</param>
/// <param name="SlotLevels">Optional spell slot levels for recovery features.</param>
/// <param name="SkillId">Optional skill id.</param>
/// <param name="ObjectId">Optional scene object id (door/trap).</param>
public sealed record ClassFeatureActivation(
    string FeatureId,
    Guid? TargetId = null,
    IReadOnlyList<Guid>? TargetIds = null,
    string? OptionId = null,
    string? SpellId = null,
    string? ItemId = null,
    string? DamageType = null,
    Ability? Ability = null,
    int? Amount = null,
    IReadOnlyList<int>? SlotLevels = null,
    string? SkillId = null,
    string? ObjectId = null);

/// <summary>Result of activating a class feature in exploration/world state.</summary>
/// <param name="State">Updated game state.</param>
/// <param name="Success">Whether activation succeeded.</param>
/// <param name="Message">Player-facing result message.</param>
/// <param name="Error">Failure reason when unsuccessful.</param>
public sealed record ClassFeatureUseResult(
    GameState State,
    bool Success,
    string Message,
    string? Error = null);

/// <summary>Internal runtime metadata for an addressable class feature action.</summary>
internal sealed record ClassFeatureRuntimeDefinition(
    string Id,
    string Name,
    string Activation,
    string? ResourceKey,
    string[] Options,
    bool RequiresTarget,
    bool CombatOnly);

/// <summary>
/// Runtime catalog and shared helpers for class and subclass features across all 12 classes.
/// </summary>
public static partial class ClassFeatureRules
{
    /// <summary>Ability used by Fighter features.</summary>
    public const string RageResource = "rage-1";

    /// <summary>Bardic Inspiration resource key.</summary>
    public const string BardicInspirationResource = "bardic-inspiration-1";

    /// <summary>Cleric Channel Divinity resource key.</summary>
    public const string ClericChannelDivinityResource = "channel-divinity-2";

    /// <summary>Paladin Channel Divinity resource key.</summary>
    public const string PaladinChannelDivinityResource = "channel-divinity-3";

    /// <summary>Druid Wild Shape resource key.</summary>
    public const string WildShapeResource = "wild-shape-2";

    /// <summary>Monk Focus resource key.</summary>
    public const string FocusResource = "monks-focus-2";

    /// <summary>Sorcery Points resource key.</summary>
    public const string SorceryPointsResource = "sorcery-points";

    private static readonly Dictionary<string, ClassFeatureRuntimeDefinition> RuntimeDefinitions = CreateRuntimeDefinitions();

    private static readonly HashSet<string> OnHitFeatureIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "brutal-strike-9",
        "stunning-strike-5",
        "quivering-palm",
        "paladins-smite-2",
        "cunning-strike-5",
        "improved-cunning-strike-11",
        "devious-strikes-14",
        "supreme-sneak",
        "hurl-through-hell",
        "open-hand-technique",
    };

    private static readonly string[] CunningStrikeOptions =
    {
        "cunning-poison",
        "cunning-trip",
        "cunning-withdraw",
        "cunning-daze",
        "cunning-knockout",
        "cunning-obscure",
        "cunning-stealth-attack",
    };

    /// <summary>Gets all direct-activation feature ids implemented by the runtime.</summary>
    public static IReadOnlyCollection<string> RuntimeActionIds => RuntimeDefinitions.Keys;

    /// <summary>Gets feature ids supported as optional on-hit riders.</summary>
    public static IReadOnlyCollection<string> OnHitRuntimeIds => OnHitFeatureIds;

    /// <summary>Gets the Cunning Strike option ids.</summary>
    public static IReadOnlyCollection<string> CunningStrikeOptionIds => CunningStrikeOptions;

    /// <summary>Determines whether a feature has a direct runtime activation definition.</summary>
    /// <param name="featureId">Feature id.</param>
    /// <returns>True when directly activatable.</returns>
    public static bool HasRuntimeAction(string featureId)
        => RuntimeDefinitions.ContainsKey(featureId);

    /// <summary>Determines whether a feature has an on-hit runtime handler.</summary>
    /// <param name="featureId">Feature id.</param>
    /// <returns>True when handled as an on-hit option.</returns>
    public static bool HasOnHitRuntime(string featureId)
        => OnHitFeatureIds.Contains(featureId);

    internal static bool TryGetRuntimeDefinition(string featureId, out ClassFeatureRuntimeDefinition definition)
        => RuntimeDefinitions.TryGetValue(featureId, out definition!);

    /// <summary>Converts Sorcery Points into a spell slot using Font of Magic.</summary>
    /// <param name="character">Character to update.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="slotLevel">Spell slot level (1-5).</param>
    /// <param name="updated">Updated character on success.</param>
    /// <param name="error">Failure reason.</param>
    /// <returns>True on success.</returns>
    public static bool TryFontOfMagicCreateSlot(
        Character character,
        GameContent content,
        int slotLevel,
        out Character updated,
        out string? error)
    {
        updated = character;
        error = null;
        var cost = slotLevel switch { 1 => 2, 2 => 3, 3 => 5, 4 => 6, 5 => 7, _ => -1 };
        if (cost < 0)
        {
            error = "Font of Magic can create spell slots of level 1-5.";
            return false;
        }

        if (!TrySpendResource(character, content, SorceryPointsResource, cost, out var spent, out error))
        {
            return false;
        }

        var max = ProgressionRules.GetClassSpellSlots(character, content, "sorcerer");
        if (!max.TryGetValue(slotLevel, out var maxCount))
        {
            error = $"No level {slotLevel} Sorcerer spell slots are available at this level.";
            return false;
        }

        var slots = new Dictionary<int, int>(spent.Spellcasting.SlotsRemaining);
        slots.TryGetValue(slotLevel, out var current);
        if (current >= maxCount)
        {
            error = $"Level {slotLevel} spell slots are already full.";
            return false;
        }

        slots[slotLevel] = current + 1;
        updated = spent with { Spellcasting = spent.Spellcasting with { SlotsRemaining = slots } };
        return true;
    }

    /// <summary>Converts a spell slot into Sorcery Points using Font of Magic.</summary>
    /// <param name="character">Character to update.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="slotLevel">Spell slot level to expend.</param>
    /// <param name="updated">Updated character on success.</param>
    /// <param name="error">Failure reason.</param>
    /// <returns>True on success.</returns>
    public static bool TryFontOfMagicConvertSlot(
        Character character,
        GameContent content,
        int slotLevel,
        out Character updated,
        out string? error)
    {
        updated = character;
        error = null;
        if (slotLevel <= 0 || !character.Spellcasting.SlotsRemaining.TryGetValue(slotLevel, out var remaining) || remaining <= 0)
        {
            error = $"No level {slotLevel} spell slot remaining.";
            return false;
        }

        var state = ProgressionRules.GetFeatureResourceStates(character, content)
            .FirstOrDefault(resource => string.Equals(resource.FeatureId, SorceryPointsResource, StringComparison.OrdinalIgnoreCase));
        if (state is null)
        {
            error = "Sorcery Points are not available.";
            return false;
        }

        var newUsed = Math.Max(0, state.UsedUses - slotLevel);
        var uses = new Dictionary<string, int>(character.Progression.FeatureResourceUses, StringComparer.OrdinalIgnoreCase)
        {
            [state.FeatureId] = newUsed,
        };
        var slots = new Dictionary<int, int>(character.Spellcasting.SlotsRemaining);
        if (remaining <= 1)
        {
            slots.Remove(slotLevel);
        }
        else
        {
            slots[slotLevel] = remaining - 1;
        }

        updated = character with
        {
            Progression = character.Progression with { FeatureResourceUses = uses },
            Spellcasting = character.Spellcasting with { SlotsRemaining = slots },
        };
        return true;
    }

    /// <summary>Gets the class level for a character's class, or zero when absent.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="classId">Class id.</param>
    /// <returns>Class level.</returns>
    public static int GetClassLevel(Character character, string classId)
        => character.Progression.ClassLevels.TryGetValue(classId, out var level) ? level : 0;

    /// <summary>Determines whether a character has unlocked a feature id.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="featureId">Feature id.</param>
    /// <returns>True when unlocked.</returns>
    public static bool HasFeature(Character character, GameContent content, string featureId)
        => ProgressionRules.GetUnlockedFeatures(character, content)
            .Any(feature => string.Equals(feature.Feature.Id, featureId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Builds a CheckContext with derived proficiencies and Reliable Talent enabled when applicable.</summary>
    /// <param name="character">Character performing the check.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Check context.</returns>
    public static CheckContext CreateCheckContext(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var derived = SkillRules.DeriveProficiencies(character.ProficiencyGrants);
        var effects = CharacterEffectRules.Derive(character, content);
        return new CheckContext(
            character.AbilityScores,
            character.Level,
            derived,
            content.Skills,
            effects.HasPassiveFeature("reliable-talent-7"),
            effects.HasPassiveFeature("indomitable-might-18") ? character.AbilityScores[Ability.Strength] : null);
    }

    /// <summary>Gets the Monk Martial Arts die size for the character's monk level.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <returns>Die sides (d6 at level 1 scaling to d12 at level 17).</returns>
    public static int GetMartialArtsDieSides(Character character)
    {
        var level = GetClassLevel(character, "monk");
        return level >= 17 ? 12 : level >= 11 ? 10 : level >= 5 ? 8 : 6;
    }

    /// <summary>Gets the Monk Martial Arts die expression.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <returns>Dice expression such as <c>1d8</c>.</returns>
    public static DiceExpression GetMartialArtsDie(Character character)
        => new(1, GetMartialArtsDieSides(character), 0);

    /// <summary>Gets the Rage damage bonus for the character's barbarian level.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <returns>Flat Rage damage bonus.</returns>
    public static int GetRageDamageBonus(Character character)
    {
        var level = GetClassLevel(character, "barbarian");
        return level >= 16 ? 4 : level >= 9 ? 3 : 2;
    }

    /// <summary>Gets the Bardic Inspiration die sides for the character's bard level.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <returns>Die sides (d6/d8/d10/d12).</returns>
    public static int GetBardicInspirationDieSides(Character character)
    {
        var level = GetClassLevel(character, "bard");
        return level >= 15 ? 12 : level >= 10 ? 10 : level >= 5 ? 8 : 6;
    }

    /// <summary>Gets a feature save DC using the character's proficiency bonus and ability modifier.</summary>
    /// <param name="character">Character.</param>
    /// <param name="ability">Save DC ability.</param>
    /// <returns>8 + proficiency bonus + ability modifier.</returns>
    public static int GetFeatureSaveDc(Character character, Ability ability)
        => 8 + ProficiencyBonus.ForLevel(character.Level) + character.AbilityScores.Modifier(ability);

    /// <summary>Gets remaining tracked uses for a resource key.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="resourceKey">Feature/resource key.</param>
    /// <returns>Remaining uses, or null when not tracked.</returns>
    public static int? GetRemainingResourceUses(Character character, GameContent content, string resourceKey)
    {
        var state = ProgressionRules.GetFeatureResourceStates(character, content)
            .FirstOrDefault(resource => string.Equals(resource.FeatureId, resourceKey, StringComparison.OrdinalIgnoreCase));
        return state?.RemainingUses;
    }

    /// <summary>Spends one or more points from a tracked feature resource.</summary>
    /// <param name="character">Character to update.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="resourceKey">Resource/feature key.</param>
    /// <param name="points">Points to spend.</param>
    /// <param name="updated">Updated character on success.</param>
    /// <param name="error">Failure reason on failure.</param>
    /// <returns>True when the resource was available and spent.</returns>
    public static bool TrySpendResource(
        Character character,
        GameContent content,
        string resourceKey,
        int points,
        out Character updated,
        out string? error)
    {
        updated = character;
        error = null;
        if (points <= 0)
        {
            error = "Resource cost must be positive.";
            return false;
        }

        var state = ProgressionRules.GetFeatureResourceStates(character, content)
            .FirstOrDefault(resource => string.Equals(resource.FeatureId, resourceKey, StringComparison.OrdinalIgnoreCase));
        if (state is null)
        {
            error = $"Resource '{resourceKey}' is not available to this character.";
            return false;
        }

        if (state.RemainingUses < points)
        {
            error = $"{state.FeatureName} has no uses remaining" + (points > 1 ? $" (needs {points})." : ".");
            return false;
        }

        var uses = new Dictionary<string, int>(character.Progression.FeatureResourceUses, StringComparer.OrdinalIgnoreCase)
        {
            [state.FeatureId] = Math.Min(state.MaxUses, state.UsedUses + points),
        };
        updated = character with
        {
            Progression = character.Progression with { FeatureResourceUses = uses },
        };
        return true;
    }

    /// <summary>Restores spent points to a tracked feature resource.</summary>
    /// <param name="character">Character to update.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="resourceKey">Resource/feature key.</param>
    /// <param name="points">Points to restore.</param>
    /// <returns>Updated character.</returns>
    public static Character RestoreResource(Character character, GameContent content, string resourceKey, int points)
    {
        var state = ProgressionRules.GetFeatureResourceStates(character, content)
            .FirstOrDefault(resource => string.Equals(resource.FeatureId, resourceKey, StringComparison.OrdinalIgnoreCase));
        if (state is null || points <= 0)
        {
            return character;
        }

        var remaining = Math.Max(0, state.UsedUses - points);
        var uses = new Dictionary<string, int>(character.Progression.FeatureResourceUses, StringComparer.OrdinalIgnoreCase)
        {
            [state.FeatureId] = remaining,
        };
        return character with
        {
            Progression = character.Progression with { FeatureResourceUses = uses },
        };
    }

    /// <summary>Gets the character's maximum attuned magic items (Use Magic Device grants 4).</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Maximum attuned items.</returns>
    public static int GetMaxAttunedItems(Character character, GameContent content)
        => HasFeature(character, content, "use-magic-device")
            ? Math.Max(4, character.Inventory.EffectiveSettings.MaxAttunedItems)
            : character.Inventory.EffectiveSettings.MaxAttunedItems;

    /// <summary>Determines whether Use Magic Device preserves an expended charge on a d6 result of 6.</summary>
    /// <param name="character">Character using the item.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="dieResult">d6 result.</param>
    /// <returns>True when the charge should not be expended.</returns>
    public static bool PreservesMagicItemCharge(Character character, GameContent content, int dieResult)
        => dieResult == 6 && HasFeature(character, content, "use-magic-device");

    /// <summary>Gets Use Magic Device rules for reading a Spell Scroll of the given spell level.</summary>
    /// <param name="character">Character using the scroll.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="spellLevel">Spell level scribed on the scroll (0-9).</param>
    /// <returns>Scroll use rule.</returns>
    public static ScrollUseRule GetScrollUseRule(Character character, GameContent content, int spellLevel)
    {
        if (!HasFeature(character, content, "use-magic-device"))
        {
            return new ScrollUseRule(false, false, 0, Ability.Intelligence, false);
        }

        var reliable = spellLevel <= 1;
        return new ScrollUseRule(true, !reliable, 10 + Math.Max(0, spellLevel), Ability.Intelligence, !reliable);
    }

    /// <summary>Gets an active effect id for a class feature (used to persist ongoing feature state).</summary>
    /// <param name="featureId">Feature id.</param>
    /// <param name="variant">Optional variant.</param>
    /// <returns>Stable active-effect id.</returns>
    public static string FeatureEffectId(string featureId, string? variant = null)
        => string.IsNullOrWhiteSpace(variant) ? $"feature:{featureId.ToLowerInvariant()}" : $"feature:{featureId.ToLowerInvariant()}:{variant.ToLowerInvariant()}";

    /// <summary>Creates an active effect representing a class feature's ongoing state.</summary>
    /// <param name="featureId">Feature id.</param>
    /// <param name="sourceId">Source/source id string (use the character id).</param>
    /// <param name="durationRounds">Duration in rounds, or 0 for until dispelled/rest.</param>
    /// <param name="variant">Optional variant key.</param>
    /// <returns>Active effect.</returns>
    public static ActiveEffect CreateFeatureEffect(string featureId, Guid sourceId, int durationRounds = 0, string? variant = null)
    {
        var duration = durationRounds > 0
            ? new EffectDuration(DurationType.Rounds, durationRounds, DurationBoundary.RoundTick)
            : new EffectDuration(DurationType.UntilDispelled);
        return new ActiveEffect
        {
            Id = FeatureEffectId(featureId, variant),
            SourceId = sourceId == Guid.Empty ? featureId : sourceId.ToString(),
            Duration = duration,
            Stacking = EffectStacking.NoStack,
        };
    }

    /// <summary>Determines whether an active effect list contains a feature effect.</summary>
    /// <param name="effects">Effects to inspect.</param>
    /// <param name="featureId">Feature id.</param>
    /// <param name="variant">Optional variant key.</param>
    /// <returns>True when present.</returns>
    public static bool HasFeatureEffect(IReadOnlyList<ActiveEffect> effects, string featureId, string? variant = null)
    {
        var id = FeatureEffectId(featureId, variant);
        return effects.Any(effect => string.Equals(effect.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Gets all unlocked class feature actions for a character.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Activatable feature summaries.</returns>
    public static IReadOnlyList<ClassFeatureActionSummary> GetFeatureActions(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var states = ProgressionRules.GetFeatureResourceStates(character, content)
            .ToDictionary(state => state.FeatureId, StringComparer.OrdinalIgnoreCase);
        var result = new List<ClassFeatureActionSummary>();
        foreach (var unlocked in ProgressionRules.GetUnlockedFeatures(character, content))
        {
            var feature = unlocked.Feature;
            if (!RuntimeDefinitions.TryGetValue(feature.Id, out var definition))
            {
                continue;
            }

            var hasResource = !string.IsNullOrWhiteSpace(definition.ResourceKey) &&
                              states.TryGetValue(definition.ResourceKey!, out _);
            states.TryGetValue(definition.ResourceKey ?? definition.Id, out var resourceState);
            result.Add(new ClassFeatureActionSummary(
                definition.Id,
                feature.Name,
                feature.Description,
                definition.Activation,
                feature.Mechanics?.Recharge ?? resourceState?.Recharge,
                definition.ResourceKey,
                definition.ResourceKey is null ? null : resourceState?.RemainingUses,
                definition.ResourceKey is null ? null : resourceState?.MaxUses,
                GetDynamicOptions(character, content, definition),
                definition.RequiresTarget,
                definition.CombatOnly));
            _ = hasResource;
        }

        // Include Cunning Strike riders as selectable on-hit options for rogues.
        if (HasFeature(character, content, "cunning-strike-5"))
        {
            foreach (var cunning in CunningStrikeOptions)
            {
                if (cunning == "cunning-daze" && !HasFeature(character, content, "devious-strikes-14"))
                {
                    continue;
                }

                if (cunning is "cunning-knockout" or "cunning-obscure" && !HasFeature(character, content, "devious-strikes-14"))
                {
                    continue;
                }

                if (cunning == "cunning-stealth-attack" && !HasFeature(character, content, "supreme-sneak"))
                {
                    continue;
                }

                result.Add(new ClassFeatureActionSummary(
                    cunning,
                    CunningStrikeDisplayName(cunning),
                    "Cunning Strike on-hit rider (spends Sneak Attack dice).",
                    "on-hit",
                    "per-turn",
                    null,
                    null,
                    null,
                    Array.Empty<string>(),
                    RequiresTarget: true,
                    CombatOnly: true));
            }
        }

        return result;
    }

    private static IReadOnlyList<string> GetDynamicOptions(Character character, GameContent content, ClassFeatureRuntimeDefinition definition)
    {
        if (definition.Id == "wild-shape-2")
        {
            return GetWildShapeFormIds(content);
        }

        if (definition.Id == "font-of-magic-2")
        {
            return new[] { "create-slot", "convert-slot" };
        }

        if (definition.Id == "fast-hands")
        {
            return new[] { "pickpocket", "pick-lock", "disarm-trap", "utilize" };
        }

        if (definition.Id == "magical-cunning-2")
        {
            return new[] { "recover-pact-slots" };
        }

        _ = character;
        return definition.Options;
    }

    private static string CunningStrikeDisplayName(string option)
        => option switch
        {
            "cunning-poison" => "Cunning Strike: Poison",
            "cunning-trip" => "Cunning Strike: Trip",
            "cunning-withdraw" => "Cunning Strike: Withdraw",
            "cunning-daze" => "Cunning Strike: Daze",
            "cunning-knockout" => "Cunning Strike: Knock Out",
            "cunning-obscure" => "Cunning Strike: Obscure",
            "cunning-stealth-attack" => "Stealth Attack",
            _ => option,
        };

    /// <summary>Gets available beast form ids for Wild Shape.</summary>
    /// <param name="content">Loaded content.</param>
    /// <returns>Monster ids suitable for Wild Shape (beasts with low challenge rating), or fallback options.</returns>
    public static IReadOnlyList<string> GetWildShapeFormIds(GameContent content)
    {
        var beasts = content.Monsters.Values
            .Where(monster => string.Equals(monster.Type.ToString(), "Beast", StringComparison.OrdinalIgnoreCase))
            .OrderBy(monster => monster.ChallengeRating, StringComparer.OrdinalIgnoreCase)
            .ThenBy(monster => monster.Id, StringComparer.Ordinal)
            .Select(monster => monster.Id)
            .Take(8)
            .ToArray();
        return beasts.Length > 0 ? beasts : new[] { "wolf", "rat", "cat", "boar" };
    }

    /// <summary>Checks whether special short-rest recharge applies to a feature resource.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="featureId">Feature/resource id.</param>
    /// <returns>True when a Short Rest restores the resource.</returns>
    public static bool RestoresOnShortRest(Character character, string featureId)
    {
        if (string.Equals(featureId, "bardic-inspiration-1", StringComparison.OrdinalIgnoreCase))
        {
            return GetClassLevel(character, "bard") >= 5;
        }

        if (string.Equals(featureId, "stroke-of-luck-20", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    /// <summary>Determines whether a feature id is an upgrade descriptor that shares a lower-level resource pool.</summary>
    /// <param name="featureId">Feature id.</param>
    /// <returns>True when the feature upgrades an existing resource instead of owning a separate pool.</returns>
    public static bool IsUpgradeResourceFeature(string featureId)
        => featureId is "action-surge-two-uses-17" or "indomitable-two-uses-13" or "indomitable-three-uses-17";

    /// <summary>Gets canonical runtime resource maximum values for class features.</summary>
    /// <param name="character">Character to evaluate.</param>
    /// <param name="featureId">Feature id.</param>
    /// <param name="maximum">Maximum uses when handled specially.</param>
    /// <returns>True when the feature has an explicit class-feature resource rule.</returns>
    public static bool TryGetResourceMaximum(Character character, string featureId, out int maximum)
    {
        var barbarian = GetClassLevel(character, "barbarian");
        var bard = GetClassLevel(character, "bard");
        var cleric = GetClassLevel(character, "cleric");
        var druid = GetClassLevel(character, "druid");
        var fighter = GetClassLevel(character, "fighter");
        var monk = GetClassLevel(character, "monk");
        var paladin = GetClassLevel(character, "paladin");
        var ranger = GetClassLevel(character, "ranger");
        switch (featureId.ToLowerInvariant())
        {
            case "rage-1":
                maximum = barbarian >= 17 ? 6 : barbarian >= 12 ? 5 : barbarian >= 6 ? 4 : barbarian >= 3 ? 3 : 2;
                return true;
            case "bardic-inspiration-1":
                maximum = Math.Max(1, character.AbilityScores.Modifier(Ability.Charisma));
                return true;
            case "channel-divinity-2":
                maximum = cleric >= 18 ? 4 : cleric >= 6 ? 3 : 2;
                return true;
            case "channel-divinity-3":
                maximum = paladin >= 11 ? 3 : 2;
                return true;
            case "wild-shape-2":
                maximum = druid >= 17 ? 4 : druid >= 6 ? 3 : 2;
                return true;
            case "monks-focus-2":
                maximum = Math.Max(2, monk);
                return true;
            case "second-wind-1":
                maximum = fighter >= 10 ? 4 : fighter >= 4 ? 3 : 2;
                return true;
            case "action-surge-one-use-2":
                maximum = fighter >= 17 ? 2 : 1;
                return true;
            case "indomitable-one-use-9":
                maximum = fighter >= 17 ? 3 : fighter >= 13 ? 2 : 1;
                return true;
            case "lay-on-hands-1":
                maximum = Math.Max(5, 5 * paladin);
                return true;
            case "innate-sorcery-1":
                maximum = 2;
                return true;
            case "stroke-of-luck-20":
                maximum = 1;
                return true;
            case "wholeness-of-body":
            case "natures-veil-14":
            case "tireless-10":
                maximum = Math.Max(1, character.AbilityScores.Modifier(Ability.Wisdom));
                return true;
            case "dark-ones-own-luck":
                maximum = Math.Max(1, character.AbilityScores.Modifier(Ability.Charisma));
                return true;
            case "uncanny-metabolism-2":
            case "overchannel":
            case "intimidating-presence":
                maximum = 1;
                return true;
            case "arcane-recovery-1":
            case "natural-recovery":
            case "divine-intervention-10":
            case "paladins-smite-2":
            case "faithful-steed-5":
            case "contact-patron-9":
            case "wild-companion-2":
            case "magical-cunning-2":
            case "dragon-wings":
            case "holy-nimbus":
            case "hurl-through-hell":
                maximum = 1;
                return true;
            case "favored-enemy-1":
                maximum = ranger >= 5 ? 3 : 2;
                return true;
            default:
                maximum = 0;
                return false;
        }
    }

    private static Dictionary<string, ClassFeatureRuntimeDefinition> CreateRuntimeDefinitions()
    {
        var definitions = new[]
        {
            // Barbarian
            new ClassFeatureRuntimeDefinition("rage-1", "Rage", "bonus-action", RageResource, Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("reckless-attack-2", "Reckless Attack", "free", null, Array.Empty<string>(), false, true),
            new ClassFeatureRuntimeDefinition("instinctive-pounce-7", "Instinctive Pounce", "bonus-action", RageResource, Array.Empty<string>(), false, true),
            new ClassFeatureRuntimeDefinition("brutal-strike-9", "Brutal Strike", "on-hit", null, Array.Empty<string>(), true, true),
            new ClassFeatureRuntimeDefinition("intimidating-presence", "Intimidating Presence", "bonus-action", null, Array.Empty<string>(), true, true),

            // Bard
            new ClassFeatureRuntimeDefinition("bardic-inspiration-1", "Bardic Inspiration", "bonus-action", BardicInspirationResource, Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("cutting-words", "Cutting Words", "reaction", BardicInspirationResource, Array.Empty<string>(), true, true),
            new ClassFeatureRuntimeDefinition("peerless-skill", "Peerless Skill", "reaction", BardicInspirationResource, Array.Empty<string>(), false, false),

            // Cleric
            new ClassFeatureRuntimeDefinition("channel-divinity-2", "Channel Divinity", "action", ClericChannelDivinityResource, new[] { "divine-spark", "turn-undead" }, false, false),
            new ClassFeatureRuntimeDefinition("divine-intervention-10", "Divine Intervention", "action", "divine-intervention-10", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("preserve-life", "Preserve Life", "action", ClericChannelDivinityResource, Array.Empty<string>(), false, false),

            // Druid
            new ClassFeatureRuntimeDefinition("wild-shape-2", "Wild Shape", "bonus-action", WildShapeResource, GetWildShapeFormIdsForCatalog(), false, false),
            new ClassFeatureRuntimeDefinition("wild-companion-2", "Wild Companion", "action", "wild-companion-2", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("wild-resurgence-5", "Wild Resurgence", "free", null, new[] { "slot-to-wild-shape", "wild-shape-to-slot" }, false, false),
            new ClassFeatureRuntimeDefinition("lands-aid", "Land's Aid", "action", null, Array.Empty<string>(), true, false),
            new ClassFeatureRuntimeDefinition("natural-recovery", "Natural Recovery", "action", "natural-recovery", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("natures-sanctuary", "Nature's Sanctuary", "bonus-action", null, Array.Empty<string>(), false, false),

            // Fighter
            new ClassFeatureRuntimeDefinition("second-wind-1", "Second Wind", "bonus-action", "second-wind-1", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("action-surge-one-use-2", "Action Surge", "free", "action-surge-one-use-2", Array.Empty<string>(), false, true),
            new ClassFeatureRuntimeDefinition("tactical-mind-2", "Tactical Mind", "free", "second-wind-1", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("tactical-shift-5", "Tactical Shift", "free", null, Array.Empty<string>(), false, true),
            new ClassFeatureRuntimeDefinition("indomitable-one-use-9", "Indomitable", "reaction", "indomitable-one-use-9", Array.Empty<string>(), false, true),

            // Monk
            new ClassFeatureRuntimeDefinition("martial-arts-1", "Martial Arts", "bonus-action", null, Array.Empty<string>(), true, true),
            new ClassFeatureRuntimeDefinition("monks-focus-2", "Monk's Focus", "bonus-action", FocusResource, new[] { "flurry-of-blows", "patient-defense", "step-of-the-wind" }, false, true),
            new ClassFeatureRuntimeDefinition("uncanny-metabolism-2", "Uncanny Metabolism", "free", "uncanny-metabolism-2", Array.Empty<string>(), false, true),
            new ClassFeatureRuntimeDefinition("deflect-attacks-3", "Deflect Attacks", "reaction", null, Array.Empty<string>(), false, true),
            new ClassFeatureRuntimeDefinition("stunning-strike-5", "Stunning Strike", "on-hit", FocusResource, Array.Empty<string>(), true, true),
            new ClassFeatureRuntimeDefinition("wholeness-of-body", "Wholeness of Body", "bonus-action", "wholeness-of-body", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("quivering-palm", "Quivering Palm", "action", FocusResource, new[] { "end" }, true, true),

            // Paladin
            new ClassFeatureRuntimeDefinition("lay-on-hands-1", "Lay On Hands", "action", "lay-on-hands-1", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("paladins-smite-2", "Paladin's Smite", "on-hit", "paladins-smite-2", Array.Empty<string>(), true, true),
            new ClassFeatureRuntimeDefinition("channel-divinity-3", "Channel Divinity", "action", PaladinChannelDivinityResource, new[] { "divine-sense", "abjure-foes" }, false, false),
            new ClassFeatureRuntimeDefinition("abjure-foes-9", "Abjure Foes", "bonus-action", PaladinChannelDivinityResource, Array.Empty<string>(), true, true),
            new ClassFeatureRuntimeDefinition("faithful-steed-5", "Faithful Steed", "action", "faithful-steed-5", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("sacred-weapon", "Sacred Weapon", "bonus-action", PaladinChannelDivinityResource, Array.Empty<string>(), false, true),
            new ClassFeatureRuntimeDefinition("holy-nimbus", "Holy Nimbus", "bonus-action", "holy-nimbus", Array.Empty<string>(), false, true),

            // Ranger
            new ClassFeatureRuntimeDefinition("favored-enemy-1", "Favored Enemy", "bonus-action", "favored-enemy-1", Array.Empty<string>(), true, false),
            new ClassFeatureRuntimeDefinition("tireless-10", "Tireless", "action", null, Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("natures-veil-14", "Nature's Veil", "bonus-action", "natures-veil-14", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("superior-hunters-defense", "Superior Hunter's Defense", "reaction", null, Array.Empty<string>(), false, true),

            // Rogue / Thief
            new ClassFeatureRuntimeDefinition("cunning-action-2", "Cunning Action", "bonus-action", null, new[] { "dash", "disengage", "hide" }, false, true),
            new ClassFeatureRuntimeDefinition("steady-aim-3", "Steady Aim", "bonus-action", null, Array.Empty<string>(), false, true),
            new ClassFeatureRuntimeDefinition("fast-hands", "Fast Hands", "bonus-action", null, new[] { "pickpocket", "pick-lock", "disarm-trap", "utilize" }, false, false),
            new ClassFeatureRuntimeDefinition("stroke-of-luck-20", "Stroke of Luck", "free", "stroke-of-luck-20", Array.Empty<string>(), false, false),

            // Sorcerer
            new ClassFeatureRuntimeDefinition("innate-sorcery-1", "Innate Sorcery", "bonus-action", "innate-sorcery-1", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("font-of-magic-2", "Font of Magic", "bonus-action", SorceryPointsResource, new[] { "create-slot", "convert-slot" }, false, false),
            new ClassFeatureRuntimeDefinition("sorcery-incarnate-7", "Sorcery Incarnate", "bonus-action", null, Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("dragon-wings", "Dragon Wings", "bonus-action", "dragon-wings", Array.Empty<string>(), false, false),

            // Warlock
            new ClassFeatureRuntimeDefinition("magical-cunning-2", "Magical Cunning", "action", "magical-cunning-2", new[] { "recover-pact-slots" }, false, false),
            new ClassFeatureRuntimeDefinition("contact-patron-9", "Contact Patron", "action", "contact-patron-9", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("hurl-through-hell", "Hurl Through Hell", "on-hit", "hurl-through-hell", Array.Empty<string>(), true, true),

            // Wizard
            new ClassFeatureRuntimeDefinition("arcane-recovery-1", "Arcane Recovery", "action", "arcane-recovery-1", Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("memorize-spell-5", "Memorize Spell", "action", null, Array.Empty<string>(), false, false),
            new ClassFeatureRuntimeDefinition("overchannel", "Overchannel", "on-cast", "overchannel", Array.Empty<string>(), false, true),
        };
        return definitions.ToDictionary(definition => definition.Id, StringComparer.OrdinalIgnoreCase);
    }

    private static string[] GetWildShapeFormIdsForCatalog()
        => new[] { "wolf", "rat", "cat", "boar", "black-bear", "constrictor-snake", "eagle", "panther" };
}

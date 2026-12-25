// <copyright file="SpellRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Kinds of spell cast sources.</summary>
public enum SpellCastSourceKind
{
    /// <summary>Cantrip cast without expending a slot.</summary>
    Cantrip,

    /// <summary>Expends a spell slot at a chosen level.</summary>
    SpellSlot,

    /// <summary>Ritual cast taking 10 minutes longer and no slot.</summary>
    Ritual,

    /// <summary>Free cast from a feature/effect pool.</summary>
    FreeCast,

    /// <summary>Innate or at-will cast with no slot.</summary>
    Innate,

    /// <summary>Cast at will at lowest level without expending a slot (Spell Mastery).</summary>
    AtWill,
}

/// <summary>Structured Metamagic and spell-cast modifiers selected for one casting.</summary>
/// <param name="MetamagicOptions">Selected Metamagic option ids.</param>
/// <param name="TransmutedDamageType">Replacement damage type for Transmuted Spell.</param>
/// <param name="HeightenedTargetId">Optional target combatant id for Heightened Spell.</param>
public sealed record SpellCastModifiers(
    IReadOnlySet<string> MetamagicOptions,
    DamageType? TransmutedDamageType = null,
    Guid? HeightenedTargetId = null)
{
    /// <summary>Gets empty modifiers.</summary>
    public static SpellCastModifiers None { get; } = new(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

    /// <summary>Gets whether an option was selected.</summary>
    /// <param name="id">Metamagic option id.</param>
    /// <returns>True when selected.</returns>
    public bool Has(string id) => this.MetamagicOptions.Contains(id);
}

/// <summary>Typed description of how a spell is being cast.</summary>
/// <param name="Kind">Cast source kind.</param>
/// <param name="SlotLevel">Slot level for slot casts.</param>
/// <param name="SourceId">Free-cast source key for free casts.</param>
public sealed record SpellCastSource(
    SpellCastSourceKind Kind,
    int? SlotLevel = null,
    string? SourceId = null);

/// <summary>One legal way to cast a spell.</summary>
/// <param name="Source">Cast source.</param>
/// <param name="EffectiveSpellLevel">Slot level driving scaling (spell level for non-slot casts).</param>
/// <param name="Description">Display description.</param>
public sealed record SpellCastOption(
    SpellCastSource Source,
    int EffectiveSpellLevel,
    string Description);

/// <summary>Result of querying whether/how a spell can be cast.</summary>
/// <param name="CanCast">Whether any cast option is legal.</param>
/// <param name="Options">Legal cast options.</param>
/// <param name="Errors">Reasons casting is unavailable.</param>
public sealed record SpellCastOptions(
    bool CanCast,
    IReadOnlyList<SpellCastOption> Options,
    IReadOnlyList<string> Errors);

/// <summary>Environmental/action constraints checked during cast option generation.</summary>
/// <param name="InCombat">Whether combat is active (disallows 10-minute rituals).</param>
/// <param name="CanSpeak">Whether the caster can speak for Verbal components.</param>
/// <param name="FreeHands">Number of free hands available.</param>
/// <param name="HasSpellFocus">Whether a focus or component pouch is available.</param>
/// <param name="BonusActionSpellCastThisTurn">Whether a Bonus Action spell was already cast this turn.</param>
/// <param name="Subtle">Whether Subtle Spell ignores non-costed Verbal/Somatic/Material components.</param>
public sealed record SpellCastEnvironment(
    bool InCombat = false,
    bool CanSpeak = true,
    int FreeHands = 2,
    bool HasSpellFocus = true,
    bool BonusActionSpellCastThisTurn = false,
    bool Subtle = false);

/// <summary>Scaled spell effect primitive for a given slot/character level.</summary>
/// <param name="Kind">Effect kind (damage/healing/condition/utility).</param>
/// <param name="Dice">Scaled dice expression, if any.</param>
/// <param name="DamageType">Damage type, if any.</param>
/// <param name="ConditionId">Condition content id, if any.</param>
/// <param name="UtilityTag">Utility tag, if any.</param>
/// <param name="Notes">Optional notes.</param>
public sealed record ScaledSpellEffect(
    string Kind,
    DiceExpression? Dice,
    DamageType? DamageType,
    string? ConditionId,
    string? UtilityTag,
    string? Notes);

/// <summary>Result of a successful spell cast (slot/source consumed, concentration updated).</summary>
/// <param name="Character">Updated character.</param>
/// <param name="SpellId">Cast spell id.</param>
/// <param name="Source">Cast source used.</param>
/// <param name="EffectiveSlotLevel">Slot level used for scaling.</param>
/// <param name="Effects">Scaled structured effects.</param>
/// <param name="StartedConcentration">Whether this spell started/maintained concentration.</param>
/// <param name="EndedConcentrationSpellId">Previous concentration spell ended by this cast.</param>
public sealed record SpellCastResult(
    Character Character,
    string SpellId,
    SpellCastSource Source,
    int EffectiveSlotLevel,
    IReadOnlyList<ScaledSpellEffect> Effects,
    bool StartedConcentration,
    string? EndedConcentrationSpellId);

/// <summary>One rolled spell effect.</summary>
/// <param name="Kind">Effect kind.</param>
/// <param name="Dice">Dice expression rolled, if any.</param>
/// <param name="Roll">Roll details, if any.</param>
/// <param name="DamageType">Damage type, if any.</param>
/// <param name="ConditionId">Condition id, if any.</param>
public sealed record SpellEffectRoll(
    string Kind,
    DiceExpression? Dice,
    DiceRoll? Roll,
    DamageType? DamageType,
    string? ConditionId);

/// <summary>Result of rolling all scaled spell effects deterministically.</summary>
/// <param name="Effects">Rolled effect results.</param>
/// <param name="Rng">Updated RNG state.</param>
public sealed record SpellRollResult(
    IReadOnlyList<SpellEffectRoll> Effects,
    RngState Rng);

/// <summary>Result of a concentration check.</summary>
/// <param name="Maintained">Whether concentration was maintained.</param>
/// <param name="Total">Check total.</param>
/// <param name="Dc">Concentration DC.</param>
/// <param name="Rng">Updated RNG state.</param>
/// <param name="Character">Updated character with concentration cleared on failure.</param>
/// <param name="EndedSpellId">Spell id whose concentration ended, if any.</param>
public sealed record ConcentrationCheckResult(
    bool Maintained,
    int Total,
    int Dc,
    RngState Rng,
    Character Character,
    string? EndedSpellId);

/// <summary>Time and gold cost for spellbook copy operations.</summary>
/// <param name="Hours">Hours required.</param>
/// <param name="GoldPieces">Gold cost.</param>
public sealed record SpellbookCost(int Hours, int GoldPieces);

/// <summary>
/// Pure SRD 5.2.1 spellcasting rules: slots, preparation, spellbook, cast sources, scaling, math, and concentration (ADR 0010).
/// </summary>
public static class SpellRules
{
    /// <summary>
    /// Gets the spellcasting ability for a class in the character's progression.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Optional class id; defaults to first caster class.</param>
    /// <returns>Spellcasting ability, or null when not a caster.</returns>
    public static Ability? GetSpellcastingAbility(Character character, GameContent content, string? classId = null)
    {
        var classDefinition = ResolveCasterClass(character, content, classId, required: false);
        return classDefinition?.Spellcasting?.SpellcastingAbility;
    }

    /// <summary>
    /// Gets spell save DC = 8 + Proficiency Bonus + spellcasting ability modifier.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Optional class id.</param>
    /// <returns>Spell save DC.</returns>
    public static int GetSpellSaveDC(Character character, GameContent content, string? classId = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var classDefinition = ResolveCasterClass(character, content, classId, required: true)!;
        var ability = classDefinition.Spellcasting!.SpellcastingAbility;
        var effects = CharacterEffectRules.Derive(character, content);
        return 8 + ProficiencyBonus.ForLevel(character.Level) + character.AbilityScores.Modifier(ability) + effects.SpellSaveDcBonus;
    }

    /// <summary>
    /// Gets spell attack bonus = Proficiency Bonus + spellcasting ability modifier.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Optional class id.</param>
    /// <returns>Spell attack bonus.</returns>
    public static int GetSpellAttackBonus(Character character, GameContent content, string? classId = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var classDefinition = ResolveCasterClass(character, content, classId, required: true)!;
        var ability = classDefinition.Spellcasting!.SpellcastingAbility;
        var effects = CharacterEffectRules.Derive(character, content);
        return ProficiencyBonus.ForLevel(character.Level) + character.AbilityScores.Modifier(ability) + effects.SpellAttackBonus;
    }

    /// <summary>
    /// Gets the maximum cantrips known for a class at the character's class level.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Class id.</param>
    /// <returns>Maximum cantrips.</returns>
    public static int GetMaxCantrips(Character character, GameContent content, string classId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var classDefinition = ResolveClass(content, classId);
        if (classDefinition.Spellcasting is null)
        {
            return 0;
        }

        var classLevel = GetClassLevel(character, classDefinition.Id);
        return classLevel > 0 &&
               classDefinition.Spellcasting.CantripsKnownByLevel is not null &&
               classDefinition.Spellcasting.CantripsKnownByLevel.TryGetValue(classLevel, out var limit)
            ? limit
            : classDefinition.Spellcasting.CantripsKnownAtLevel1;
    }

    /// <summary>
    /// Gets the maximum prepared/known leveled spells for a class at the character's class level.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Class id.</param>
    /// <returns>Maximum prepared spells.</returns>
    public static int GetMaxPreparedSpells(Character character, GameContent content, string classId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var classDefinition = ResolveClass(content, classId);
        if (classDefinition.Spellcasting is null)
        {
            return 0;
        }

        var classLevel = GetClassLevel(character, classDefinition.Id);
        return classLevel > 0 && classDefinition.Spellcasting.SpellsKnownByLevel.TryGetValue(classLevel, out var limit)
            ? limit
            : 0;
    }

    /// <summary>
    /// Gets the maximum invocations known for a class at the character's class level.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Class id.</param>
    /// <returns>Maximum invocations.</returns>
    public static int GetMaxInvocations(Character character, GameContent content, string classId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var classDefinition = ResolveClass(content, classId);
        if (classDefinition.Spellcasting?.InvocationsKnownByLevel is null)
        {
            return 0;
        }

        var classLevel = GetClassLevel(character, classDefinition.Id);
        return classLevel > 0 && classDefinition.Spellcasting.InvocationsKnownByLevel.TryGetValue(classLevel, out var limit)
            ? limit
            : 0;
    }

    /// <summary>
    /// Gets the highest spell level the class can currently cast from slots.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Class id.</param>
    /// <returns>Highest castable spell level, or 0 when no slots are available.</returns>
    public static int GetMaxCastableSpellLevel(Character character, GameContent content, string classId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var classDefinition = ResolveClass(content, classId);
        var classLevel = GetClassLevel(character, classDefinition.Id);
        if (classDefinition.Spellcasting is null ||
            classLevel <= 0 ||
            !classDefinition.Spellcasting.SpellSlotsByLevel.TryGetValue(classLevel, out var slots))
        {
            return 0;
        }

        return slots.Where(kvp => kvp.Value > 0).Select(kvp => kvp.Key).DefaultIfEmpty(0).Max();
    }

    /// <summary>
    /// Initializes spellcasting state for character creation or a level-up helper.
    /// </summary>
    /// <param name="character">Character to initialize.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Spellcasting class id.</param>
    /// <param name="cantrips">Chosen cantrip ids.</param>
    /// <param name="preparedSpells">Chosen prepared spell ids.</param>
    /// <param name="spellbook">Wizard spellbook spell ids when applicable.</param>
    /// <param name="invocations">Chosen invocation ids when applicable.</param>
    /// <param name="alwaysPrepared">Always-prepared spell ids granted by features.</param>
    /// <param name="innateSpells">Innate/at-will spell ids granted by features.</param>
    /// <returns>Updated character with initialized spellcasting.</returns>
    public static Character InitializeSpellcasting(
        Character character,
        GameContent content,
        string classId,
        IReadOnlyList<string> cantrips,
        IReadOnlyList<string> preparedSpells,
        IReadOnlyList<string>? spellbook = null,
        IReadOnlyList<string>? invocations = null,
        IReadOnlyList<string>? alwaysPrepared = null,
        IReadOnlyList<string>? innateSpells = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(cantrips);
        ArgumentNullException.ThrowIfNull(preparedSpells);
        var classDefinition = ResolveClass(content, classId);
        var spellcasting = classDefinition.Spellcasting
            ?? throw new InvalidOperationException($"Class '{classDefinition.Id}' is not a spellcasting class.");
        var classLevel = GetClassLevel(character, classDefinition.Id);
        if (classLevel < 1)
        {
            throw new InvalidOperationException($"Character has no levels in class '{classDefinition.Id}'.");
        }

        ValidateSpellList(content, classDefinition, cantrips, expectedLevel: 0, maxCount: GetMaxCantrips(character, content, classId), "cantrips");
        ValidateSpellList(content, classDefinition, preparedSpells, expectedLevel: null, maxCount: GetMaxPreparedSpells(character, content, classId), "prepared spells");
        var maxSpellLevel = GetMaxCastableSpellLevel(character, content, classId);
        foreach (var spellId in preparedSpells)
        {
            var spell = ResolveSpell(content, spellId);
            if (spell.Level < 1 || spell.Level > maxSpellLevel)
            {
                throw new InvalidOperationException($"Spell '{spellId}' is not castable at the current class level.");
            }
        }

        var usesSpellbook = UsesSpellbook(classDefinition);
        if (usesSpellbook)
        {
            var book = spellbook ?? Array.Empty<string>();
            ValidateSpellList(content, classDefinition, book, expectedLevel: null, maxCount: null, "spellbook");
            if (book.Count(id => ResolveSpell(content, id).Level == 1) < 6)
            {
                throw new InvalidOperationException("A spellbook class requires at least six level-1 spells in its spellbook.");
            }

            if (book.Any(id =>
            {
                var level = ResolveSpell(content, id).Level;
                return level < 1 || level > maxSpellLevel;
            }))
            {
                throw new InvalidOperationException("Initial spellbook spells must be castable at the current class level.");
            }

            foreach (var prepared in preparedSpells)
            {
                if (!book.Contains(prepared, StringComparer.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Prepared spell '{prepared}' must be in the spellbook.");
                }
            }
        }
        else if (spellbook is { Count: > 0 })
        {
            throw new InvalidOperationException($"Class '{classDefinition.Id}' does not use a spellbook.");
        }

        var maxInvocations = GetMaxInvocations(character, content, classId);
        var selectedInvocations = invocations ?? Array.Empty<string>();
        if (selectedInvocations.Count > maxInvocations)
        {
            throw new InvalidOperationException("Too many invocations selected.");
        }

        ValidateOptionalSpellIds(content, alwaysPrepared, "always-prepared spells");
        ValidateOptionalSpellIds(content, innateSpells, "innate spells");
        var slots = GetMaxSlots(character, content, classId);
        return character with
        {
            Spellcasting = new SpellcastingState(
                cantrips.ToArray(),
                preparedSpells.ToArray(),
                usesSpellbook ? spellbook!.ToArray() : Array.Empty<string>(),
                slots,
                alwaysPrepared?.ToArray(),
                selectedInvocations.ToArray(),
                innateSpells?.ToArray()),
        };
    }

    /// <summary>
    /// Replaces prepared spells after a Long Rest, validating class list, spellbook, and limits.
    /// </summary>
    /// <param name="character">Current character.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Class id whose prepared list is changing.</param>
    /// <param name="preparedSpells">New prepared spell list.</param>
    /// <param name="inCombat">Whether combat is active (preparation disallowed).</param>
    /// <param name="completedLongRest">Whether a Long Rest was completed.</param>
    /// <returns>Updated character.</returns>
    public static Character PrepareSpells(
        Character character,
        GameContent content,
        string classId,
        IReadOnlyList<string> preparedSpells,
        bool inCombat = false,
        bool completedLongRest = true)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(preparedSpells);
        if (inCombat)
        {
            throw new InvalidOperationException("Cannot prepare spells during combat.");
        }

        if (!completedLongRest)
        {
            throw new InvalidOperationException("Prepared spells can only change after finishing a Long Rest.");
        }

        var classDefinition = ResolveClass(content, classId);
        if (classDefinition.Spellcasting is null)
        {
            throw new InvalidOperationException($"Class '{classDefinition.Id}' is not a spellcasting class.");
        }

        ValidateSpellList(content, classDefinition, preparedSpells, expectedLevel: null, maxCount: GetMaxPreparedSpells(character, content, classId), "prepared spells");
        var maxSpellLevel = GetMaxCastableSpellLevel(character, content, classId);
        var usesSpellbook = UsesSpellbook(classDefinition);
        var effectiveSpellbook = GetEffectiveSpellbook(character, content);
        var effects = CharacterEffectRules.Derive(character, content);
        foreach (var spellId in preparedSpells)
        {
            var spell = ResolveSpell(content, spellId);
            if (spell.Level < 1 || spell.Level > maxSpellLevel)
            {
                throw new InvalidOperationException($"Spell '{spellId}' is not castable at the current class level.");
            }

            if (spell.Level == 0)
            {
                throw new InvalidOperationException("Cantrips cannot be prepared.");
            }

            if (usesSpellbook && !effectiveSpellbook.Contains(spellId, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Spell '{spellId}' must be in the spellbook to prepare.");
            }

            if (character.Spellcasting.AlwaysPrepared.Contains(spellId, StringComparer.OrdinalIgnoreCase) ||
                effects.AlwaysPreparedSpells.Contains(spellId, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Spell '{spellId}' is always prepared and cannot be prepared again.");
            }
        }

        return character with
        {
            Spellcasting = character.Spellcasting with { PreparedSpells = preparedSpells.ToArray() },
        };
    }

    /// <summary>
    /// Adds a spell to a spellbook class's spellbook.
    /// </summary>
    /// <param name="character">Current character.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Spellbook class id.</param>
    /// <param name="spellId">Spell id to add.</param>
    /// <returns>Updated character.</returns>
    public static Character AddSpellToSpellbook(
        Character character,
        GameContent content,
        string classId,
        string spellId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var classDefinition = ResolveClass(content, classId);
        if (!UsesSpellbook(classDefinition))
        {
            throw new InvalidOperationException($"Class '{classDefinition.Id}' does not use a spellbook.");
        }

        var spell = ResolveSpell(content, spellId);
        if (!IsSpellOnClassList(spell, classDefinition))
        {
            throw new InvalidOperationException($"Spell '{spellId}' is not on the {classDefinition.Name} spell list.");
        }

        if (spell.Level < 1)
        {
            throw new InvalidOperationException("Cantrips are not added to the spellbook.");
        }

        if (character.Spellcasting.Spellbook.Contains(spellId, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Spell '{spellId}' is already in the spellbook.");
        }

        return character with
        {
            Spellcasting = character.Spellcasting with
            {
                Spellbook = character.Spellcasting.Spellbook.Append(spellId).ToArray(),
            },
        };
    }

    /// <summary>
    /// Removes a spell from a spellbook class's spellbook.
    /// </summary>
    /// <param name="character">Current character.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Spellbook class id.</param>
    /// <param name="spellId">Spell id to remove.</param>
    /// <returns>Updated character.</returns>
    public static Character RemoveSpellFromSpellbook(
        Character character,
        GameContent content,
        string classId,
        string spellId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var classDefinition = ResolveClass(content, classId);
        if (!UsesSpellbook(classDefinition))
        {
            throw new InvalidOperationException($"Class '{classDefinition.Id}' does not use a spellbook.");
        }

        _ = ResolveSpell(content, spellId);
        if (!character.Spellcasting.Spellbook.Contains(spellId, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Spell '{spellId}' is not in the spellbook.");
        }

        return character with
        {
            Spellcasting = character.Spellcasting with
            {
                Spellbook = character.Spellcasting.Spellbook.Where(id => !string.Equals(id, spellId, StringComparison.OrdinalIgnoreCase)).ToArray(),
            },
        };
    }

    /// <summary>
    /// Gets SRD spellbook copy-in time and gold costs.
    /// </summary>
    /// <param name="spellLevel">Spell level.</param>
    /// <returns>Copy-in cost.</returns>
    public static SpellbookCost GetSpellbookCopyCost(int spellLevel)
    {
        if (spellLevel < 1 || spellLevel > 9)
        {
            throw new ArgumentOutOfRangeException(nameof(spellLevel), "Spell level must be 1-9.");
        }

        return new SpellbookCost(2 * spellLevel, 50 * spellLevel);
    }

    /// <summary>
    /// Gets SRD spellbook copy-out time and gold costs.
    /// </summary>
    /// <param name="spellLevel">Spell level.</param>
    /// <returns>Copy-out cost.</returns>
    public static SpellbookCost GetSpellbookRemovalCost(int spellLevel)
    {
        if (spellLevel < 1 || spellLevel > 9)
        {
            throw new ArgumentOutOfRangeException(nameof(spellLevel), "Spell level must be 1-9.");
        }

        return new SpellbookCost(spellLevel, 10 * spellLevel);
    }

    /// <summary>
    /// Gets the number of Wizard-style spellbook additions for a class level.
    /// </summary>
    /// <param name="classLevel">Class level.</param>
    /// <returns>Six at level 1, otherwise two.</returns>
    public static int GetSpellbookLevelUpAdditions(int classLevel)
    {
        if (classLevel < 1 || classLevel > 20)
        {
            throw new ArgumentOutOfRangeException(nameof(classLevel), "Class level must be 1-20.");
        }

        return classLevel == 1 ? 6 : 2;
    }

    /// <summary>
    /// Gets all spells on a class's spell list.
    /// </summary>
    /// <param name="character">Character only used for signature consistency.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="classId">Class id.</param>
    /// <returns>Spells on the class list.</returns>
    public static IReadOnlyList<SpellDefinition> GetSpellList(Character character, GameContent content, string classId)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var classDefinition = ResolveClass(content, classId);
        return content.Spells.Values.Where(spell => IsSpellOnClassList(spell, classDefinition)).ToArray();
    }

    /// <summary>
    /// Queries legal ways to cast a spell in an environment.
    /// </summary>
    /// <param name="character">Caster character.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="spellId">Spell id.</param>
    /// <param name="environment">Optional environmental/action constraints.</param>
    /// <returns>Cast options or explicit reasons.</returns>
    public static SpellCastOptions GetCastOptions(
        Character character,
        GameContent content,
        string spellId,
        SpellCastEnvironment? environment = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        environment ??= new SpellCastEnvironment();
        var errors = new List<string>();
        var options = new List<SpellCastOption>();
        if (!content.Spells.TryGetValue(spellId, out var spell))
        {
            errors.Add($"Unknown spell id '{spellId}'.");
            return new SpellCastOptions(false, options, errors);
        }

        if (spell.Mechanics is null)
        {
            errors.Add($"Spell '{spellId}' has no structured mechanics.");
            return new SpellCastOptions(false, options, errors);
        }

        if (spell.Mechanics.Unsupported)
        {
            errors.Add($"UnsupportedSpell: {spell.Mechanics.UnsupportedReason ?? "Spell requires GM adjudication."}");
            return new SpellCastOptions(false, options, errors);
        }

        ValidateComponents(spell, environment, errors);
        if (environment.BonusActionSpellCastThisTurn && spell.Level > 0)
        {
            errors.Add("Cannot cast a leveled spell on the same turn as a Bonus Action spell.");
        }

        var casterClasses = GetCasterClasses(character, content);
        var effects = CharacterEffectRules.Derive(character, content);
        var grantedCantrips = new HashSet<string>(effects.GrantedCantrips, StringComparer.OrdinalIgnoreCase);
        foreach (var preparedGrant in effects.AlwaysPreparedSpells)
        {
            if (content.Spells.TryGetValue(preparedGrant, out var preparedSpell) && preparedSpell.Level == 0)
            {
                grantedCantrips.Add(preparedGrant);
            }
        }

        var knownClass = casterClasses.FirstOrDefault(classDefinition =>
            IsSpellKnownForClass(character, classDefinition, spell));
        var isCantripKnown = spell.Level == 0 &&
                             ((character.Spellcasting.Cantrips.Contains(spellId, StringComparer.OrdinalIgnoreCase) &&
                               casterClasses.Any(classDefinition => IsSpellOnClassList(spell, classDefinition))) ||
                              grantedCantrips.Contains(spellId));
        var isLeveledKnown = spell.Level > 0 &&
                             ((character.Spellcasting.PreparedSpells.Contains(spellId, StringComparer.OrdinalIgnoreCase) &&
                               casterClasses.Any(classDefinition => IsSpellOnClassList(spell, classDefinition))) ||
                              character.Spellcasting.AlwaysPrepared.Contains(spellId, StringComparer.OrdinalIgnoreCase) ||
                              effects.AlwaysPreparedSpells.Contains(spellId, StringComparer.OrdinalIgnoreCase));
        var effectiveSpellbook = GetEffectiveSpellbook(character, content);
        var spellbookRitual = spell.Level > 0 &&
                              spell.Ritual &&
                              casterClasses.Any(classDefinition => UsesSpellbook(classDefinition) &&
                                                                   effectiveSpellbook.Contains(spellId, StringComparer.OrdinalIgnoreCase));

        if (errors.Count == 0)
        {
            if (spell.Level == 0 && isCantripKnown)
            {
                options.Add(new SpellCastOption(new SpellCastSource(SpellCastSourceKind.Cantrip), 0, $"Cast {spell.Name} as a cantrip."));
            }
            else if (isLeveledKnown)
            {
                foreach (var slot in GetAvailableSlots(character))
                {
                    if (slot.Key >= spell.Level && slot.Value > 0)
                    {
                        options.Add(new SpellCastOption(
                            new SpellCastSource(SpellCastSourceKind.SpellSlot, slot.Key),
                            slot.Key,
                            $"Cast {spell.Name} using a level {slot.Key} spell slot."));
                    }
                }

                if (spell.Ritual && !environment.InCombat)
                {
                    options.Add(new SpellCastOption(new SpellCastSource(SpellCastSourceKind.Ritual), spell.Level, $"Cast {spell.Name} as a ritual."));
                }
            }
            else if (spellbookRitual && !environment.InCombat)
            {
                options.Add(new SpellCastOption(new SpellCastSource(SpellCastSourceKind.Ritual), spell.Level, $"Cast {spell.Name} from the spellbook as a ritual."));
            }

            if (character.Spellcasting.Innate.Contains(spellId, StringComparer.OrdinalIgnoreCase) ||
                effects.InnateSpells.Contains(spellId, StringComparer.OrdinalIgnoreCase))
            {
                options.Add(new SpellCastOption(new SpellCastSource(SpellCastSourceKind.Innate), spell.Level, $"Cast {spell.Name} innately."));
            }

            if (effects.AtWillSpells.Contains(spellId, StringComparer.OrdinalIgnoreCase))
            {
                options.Add(new SpellCastOption(new SpellCastSource(SpellCastSourceKind.AtWill), spell.Level, $"Cast {spell.Name} at will at its lowest level."));
            }

            var seenFreeCastSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (character.Spellcasting.FreeCastUses is not null)
            {
                foreach (var source in GetFreeCastSourceKeys(spellId, character.Spellcasting.FreeCastUses))
                {
                    if (character.Spellcasting.FreeCastUses[source] > 0)
                    {
                        seenFreeCastSources.Add(source);
                        options.Add(new SpellCastOption(new SpellCastSource(SpellCastSourceKind.FreeCast, SourceId: source), spell.Level, $"Cast {spell.Name} using free cast '{source}'."));
                    }
                }
            }

            foreach (var grant in effects.FreeCastSpells.Where(g => string.Equals(g.SpellId, spellId, StringComparison.OrdinalIgnoreCase)))
            {
                var existingKey = character.Spellcasting.FreeCastUses?.Keys.FirstOrDefault(key =>
                    string.Equals(key, spellId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, $"spell:{spellId}", StringComparison.OrdinalIgnoreCase));
                var source = existingKey ?? $"spell:{spellId}";
                if (seenFreeCastSources.Contains(source))
                {
                    continue;
                }

                var remaining = character.Spellcasting.FreeCastUses is not null && character.Spellcasting.FreeCastUses.TryGetValue(source, out var usedRemaining)
                    ? usedRemaining
                    : 1;
                if (remaining > 0)
                {
                    seenFreeCastSources.Add(source);
                    options.Add(new SpellCastOption(
                        new SpellCastSource(SpellCastSourceKind.FreeCast, SourceId: source),
                        spell.Level,
                        $"Cast {spell.Name} using its {(string.IsNullOrWhiteSpace(grant.Recharge) ? "granted" : grant.Recharge)} free cast."));
                }
            }
        }

        if (options.Count == 0 && errors.Count == 0)
        {
            errors.Add(knownClass is null && !spellbookRitual
                ? $"Spell '{spellId}' is not known/prepared by this character."
                : $"No spell slot or cast source is available for '{spellId}'.");
        }

        return new SpellCastOptions(errors.Count == 0 && options.Count > 0, options, errors);
    }

    /// <summary>
    /// Casts a spell using a specific source, consuming slots/uses and updating concentration.
    /// </summary>
    /// <param name="character">Caster character.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="spellId">Spell id.</param>
    /// <param name="source">Requested cast source.</param>
    /// <param name="environment">Optional environmental/action constraints.</param>
    /// <param name="modifiers">Optional Metamagic modifiers for this casting.</param>
    /// <returns>Cast result with updated character and scaled effects.</returns>
    public static SpellCastResult CastSpell(
        Character character,
        GameContent content,
        string spellId,
        SpellCastSource source,
        SpellCastEnvironment? environment = null,
        SpellCastModifiers? modifiers = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(source);
        var spell = ResolveSpell(content, spellId);
        var options = GetCastOptions(character, content, spellId, environment);
        if (!options.CanCast)
        {
            throw new InvalidOperationException(options.Errors.FirstOrDefault() ?? $"Cannot cast spell '{spellId}'.");
        }

        var option = options.Options.FirstOrDefault(o =>
            o.Source.Kind == source.Kind &&
            (o.Source.SlotLevel == source.SlotLevel) &&
            (source.SourceId is null || string.Equals(o.Source.SourceId, source.SourceId, StringComparison.OrdinalIgnoreCase)));
        if (option is null)
        {
            throw new InvalidOperationException($"Cast source '{source.Kind}' is not valid for spell '{spellId}'.");
        }

        var state = character.Spellcasting;
        var slots = new Dictionary<int, int>(state.SlotsRemaining);
        var freeCasts = state.FreeCastUses is null
            ? null
            : new Dictionary<string, int>(state.FreeCastUses, StringComparer.OrdinalIgnoreCase);
        switch (option.Source.Kind)
        {
            case SpellCastSourceKind.SpellSlot:
                var slotLevel = option.Source.SlotLevel!.Value;
                if (!slots.TryGetValue(slotLevel, out var remaining) || remaining <= 0)
                {
                    throw new InvalidOperationException($"No level {slotLevel} spell slots remaining.");
                }

                if (remaining == 1)
                {
                    slots.Remove(slotLevel);
                }
                else
                {
                    slots[slotLevel] = remaining - 1;
                }

                break;
            case SpellCastSourceKind.FreeCast:
                var key = option.Source.SourceId!;
                freeCasts ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                if (!freeCasts.TryGetValue(key, out var uses))
                {
                    uses = 1;
                }

                if (uses <= 0)
                {
                    throw new InvalidOperationException($"No free cast uses remaining for '{key}'.");
                }

                freeCasts[key] = uses - 1;
                break;
        }

        var extended = modifiers?.Has("extended-spell") == true;
        var startedConcentration = spell.Concentration || spell.Duration.Concentration;
        var previousConcentration = state.ActiveConcentrationSpellId;
        string? endedConcentration = null;
        var activeConcentrationSpell = previousConcentration;
        var activeDuration = state.ActiveConcentrationDuration;
        var activeAdvantage = state.ActiveConcentrationAdvantage;
        if (startedConcentration)
        {
            if (!string.IsNullOrWhiteSpace(previousConcentration) &&
                !string.Equals(previousConcentration, spell.Id, StringComparison.OrdinalIgnoreCase))
            {
                endedConcentration = previousConcentration;
            }

            activeConcentrationSpell = spell.Id;
            activeDuration = CreateEffectDuration(spell.Duration, concentration: true, extended);
            activeAdvantage = extended;
        }

        var effectiveLevel = option.EffectiveSpellLevel;
        if (modifiers?.Has("twinned-spell") == true && spell.Level > 0)
        {
            effectiveLevel = Math.Min(9, effectiveLevel + 1);
        }

        var updatedState = state with
        {
            SlotsRemaining = slots,
            FreeCastUses = freeCasts,
            ActiveConcentrationSpellId = activeConcentrationSpell,
            ActiveConcentrationDuration = activeDuration,
            ActiveConcentrationAdvantage = activeAdvantage,
        };
        var updatedCharacter = character with { Spellcasting = updatedState };
        var effects = GetScaledEffects(spell, effectiveLevel, character.Level);
        if (modifiers?.TransmutedDamageType is { } transmutedType)
        {
            effects = effects.Select(effect =>
                string.Equals(effect.Kind, "damage", StringComparison.OrdinalIgnoreCase)
                    ? effect with { DamageType = transmutedType }
                    : effect).ToArray();
        }

        return new SpellCastResult(
            updatedCharacter,
            spell.Id,
            option.Source,
            effectiveLevel,
            effects,
            startedConcentration,
            endedConcentration);
    }

    /// <summary>
    /// Scales spell effect dice for cantrip character-level scaling and slot-level upcasting.
    /// </summary>
    /// <param name="spell">Spell definition.</param>
    /// <param name="castSlotLevel">Effective slot level used.</param>
    /// <param name="characterLevel">Total character level for cantrip scaling.</param>
    /// <returns>Scaled effects.</returns>
    public static IReadOnlyList<ScaledSpellEffect> GetScaledEffects(
        SpellDefinition spell,
        int castSlotLevel,
        int characterLevel)
    {
        ArgumentNullException.ThrowIfNull(spell);
        var effects = new List<ScaledSpellEffect>();
        var multiplier = GetCantripDiceMultiplier(characterLevel);
        foreach (var effect in spell.Mechanics?.Effects ?? Array.Empty<StructuredSpellEffect>())
        {
            var dice = ParseDice(effect.Dice);
            if (dice is not null && spell.Level == 0)
            {
                dice = dice.Value with { Count = dice.Value.Count * multiplier };
            }
            else if (dice is not null && spell.Level > 0 && castSlotLevel > spell.Level && !string.IsNullOrWhiteSpace(effect.ScalingDice))
            {
                var scaling = ParseDice(effect.ScalingDice);
                if (scaling is not null)
                {
                    var baseLevel = effect.ScalingBaseLevel ?? spell.Level;
                    var steps = Math.Max(0, castSlotLevel - baseLevel);
                    if (steps > 0)
                    {
                        dice = CombineDice(dice.Value, scaling.Value, steps);
                    }
                }
            }

            effects.Add(new ScaledSpellEffect(
                effect.Kind,
                dice,
                effect.DamageType,
                effect.ConditionId,
                effect.UtilityTag,
                effect.Notes));
        }

        return effects;
    }

    /// <summary>
    /// Rolls all scaled spell effect dice deterministically.
    /// </summary>
    /// <param name="spell">Spell definition.</param>
    /// <param name="castSlotLevel">Effective slot level used.</param>
    /// <param name="characterLevel">Total character level.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Rolled effects and updated RNG state.</returns>
    public static SpellRollResult RollSpellEffects(
        SpellDefinition spell,
        int castSlotLevel,
        int characterLevel,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(spell);
        var scaled = GetScaledEffects(spell, castSlotLevel, characterLevel);
        var rolls = new List<SpellEffectRoll>();
        foreach (var effect in scaled)
        {
            DiceRoll? roll = null;
            if (effect.Dice is { } dice)
            {
                var (rolled, next) = rng.Roll(dice);
                roll = rolled;
                rng = next;
            }

            rolls.Add(new SpellEffectRoll(effect.Kind, effect.Dice, roll, effect.DamageType, effect.ConditionId));
        }

        return new SpellRollResult(rolls, rng);
    }

    /// <summary>
    /// Gets the cantrip scaling dice multiplier for a character level.
    /// </summary>
    /// <param name="characterLevel">Total character level.</param>
    /// <returns>Multiplier for damage dice count.</returns>
    public static int GetCantripDiceMultiplier(int characterLevel)
    {
        if (characterLevel < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(characterLevel), "Character level must be at least 1.");
        }

        if (characterLevel >= 17)
        {
            return 4;
        }

        if (characterLevel >= 11)
        {
            return 3;
        }

        return characterLevel >= 5 ? 2 : 1;
    }

    /// <summary>
    /// Rolls a Constitution saving throw for concentration after taking damage.
    /// </summary>
    /// <param name="character">Character maintaining concentration.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="damage">Damage taken.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Concentration result and updated character.</returns>
    public static ConcentrationCheckResult CheckConcentration(
        Character character,
        GameContent content,
        int damage,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        if (damage < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(damage), "Damage cannot be negative.");
        }

        var activeSpell = character.Spellcasting.ActiveConcentrationSpellId;
        var dc = Math.Max(10, damage / 2);
        if (string.IsNullOrWhiteSpace(activeSpell))
        {
            return new ConcentrationCheckResult(true, 0, dc, rng, character, null);
        }

        var incapacitated = character.CurrentHp <= 0 ||
                            character.ActiveEffects.Any(effect =>
                                string.Equals(effect.ConditionId, "incapacitated", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(effect.ConditionId, "unconscious", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(effect.ConditionId, "stunned", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(effect.ConditionId, "paralyzed", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(effect.ConditionId, "petrified", StringComparison.OrdinalIgnoreCase));
        if (incapacitated)
        {
            var broken = EndConcentration(character);
            return new ConcentrationCheckResult(false, 0, dc, rng, broken.Character, broken.EndedSpellId);
        }

        var derived = SkillRules.DeriveProficiencies(character.ProficiencyGrants);
        var context = new CheckContext(character.AbilityScores, character.Level, derived);
        var effects = CharacterEffectRules.Derive(character, content);
        var modifiers = new List<ModifierContribution>();
        if (effects.HasAdvantage("concentration-save") ||
            effects.HasAdvantage("save:constitution") ||
            effects.HasAdvantage("all") ||
            character.Spellcasting.ActiveConcentrationAdvantage)
        {
            modifiers.Add(new ModifierContribution("effects", Advantage: AdvantageState.Advantage));
        }

        if (effects.HasDisadvantage("concentration-save") || effects.HasDisadvantage("save:constitution") || effects.HasDisadvantage("all"))
        {
            modifiers.Add(new ModifierContribution("effects", Advantage: AdvantageState.Disadvantage));
        }

        var check = SkillRules.RollSavingThrow(context, Ability.Constitution, dc, modifiers, rng);
        if (check.Success)
        {
            return new ConcentrationCheckResult(true, check.Total, dc, check.NextRngState, character, null);
        }

        var ended = EndConcentration(character);
        return new ConcentrationCheckResult(false, check.Total, dc, check.NextRngState, ended.Character, ended.EndedSpellId);
    }

    /// <summary>
    /// Ends the character's active concentration and returns the ended spell id.
    /// </summary>
    /// <param name="character">Character to update.</param>
    /// <returns>Updated character and ended spell id.</returns>
    public static (Character Character, string? EndedSpellId) EndConcentration(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var ended = character.Spellcasting.ActiveConcentrationSpellId;
        if (string.IsNullOrWhiteSpace(ended))
        {
            return (character, null);
        }

        var updated = character with
        {
            Spellcasting = character.Spellcasting with
            {
                ActiveConcentrationSpellId = null,
                ActiveConcentrationDuration = null,
                ActiveConcentrationAdvantage = false,
            },
        };
        return (updated, ended);
    }

    /// <summary>
    /// Recovers spell slots on a Short or Long Rest.
    /// </summary>
    /// <param name="character">Character to update.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="restKind">Short or Long Rest.</param>
    /// <returns>Updated character.</returns>
    public static Character RecoverSlots(
        Character character,
        GameContent content,
        ProgressionRestKind restKind)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var effects = CharacterEffectRules.Derive(character, content);
        var freeCasts = character.Spellcasting.FreeCastUses is null
            ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, int>(character.Spellcasting.FreeCastUses, StringComparer.OrdinalIgnoreCase);
        foreach (var grant in effects.FreeCastSpells)
        {
            var key = $"spell:{grant.SpellId}";
            if (!freeCasts.ContainsKey(key))
            {
                freeCasts[key] = 1;
            }

            if (OptionMechanicsRules.MatchesRest(grant.Recharge, restKind))
            {
                freeCasts[key] = 1;
            }
        }

        var casterClasses = GetCasterClasses(character, content);
        if (casterClasses.Count == 0)
        {
            return character.Spellcasting.FreeCastUses is null && freeCasts.Count == 0
                ? character
                : character with { Spellcasting = character.Spellcasting with { FreeCastUses = freeCasts } };
        }

        if (restKind == ProgressionRestKind.LongRest)
        {
            var primary = casterClasses[0];
            return character with
            {
                Spellcasting = character.Spellcasting with
                {
                    SlotsRemaining = GetMaxSlots(character, content, primary.Id),
                    FreeCastUses = freeCasts,
                },
            };
        }

        var pactClass = casterClasses.FirstOrDefault(IsPactMagicClass);
        if (pactClass is null)
        {
            return character with
            {
                Spellcasting = character.Spellcasting with { FreeCastUses = freeCasts },
            };
        }

        var slots = new Dictionary<int, int>(character.Spellcasting.SlotsRemaining);
        foreach (var slot in GetMaxSlots(character, content, pactClass.Id))
        {
            slots[slot.Key] = slot.Value;
        }

        return character with
        {
            Spellcasting = character.Spellcasting with { SlotsRemaining = slots, FreeCastUses = freeCasts },
        };
    }

    /// <summary>Gets the effective spellbook including spells granted directly by choices/options.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Spellbook spell ids.</returns>
    public static IReadOnlySet<string> GetEffectiveSpellbook(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var effects = CharacterEffectRules.Derive(character, content);
        var book = new HashSet<string>(character.Spellcasting.Spellbook, StringComparer.OrdinalIgnoreCase);
        book.UnionWith(effects.GrantedSpellbookSpells);
        return book;
    }

    /// <summary>Gets effective known cantrips including granted cantrips and level-0 always-prepared spells.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Cantrip spell ids.</returns>
    public static IReadOnlySet<string> GetEffectiveCantrips(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var effects = CharacterEffectRules.Derive(character, content);
        var cantrips = new HashSet<string>(character.Spellcasting.Cantrips, StringComparer.OrdinalIgnoreCase);
        cantrips.UnionWith(effects.GrantedCantrips);
        foreach (var prepared in effects.AlwaysPreparedSpells)
        {
            if (content.Spells.TryGetValue(prepared, out var spell) && spell.Level == 0)
            {
                cantrips.Add(prepared);
            }
        }

        return cantrips;
    }

    /// <summary>Gets effective always-prepared spell ids from state and derived effects.</summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Always-prepared spell ids.</returns>
    public static IReadOnlySet<string> GetEffectiveAlwaysPrepared(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var effects = CharacterEffectRules.Derive(character, content);
        var prepared = new HashSet<string>(character.Spellcasting.AlwaysPrepared, StringComparer.OrdinalIgnoreCase);
        prepared.UnionWith(effects.AlwaysPreparedSpells);
        return prepared;
    }

    /// <summary>Gets effective casting time for a spell after option overrides (Pact of the Chain Find Familiar).</summary>
    /// <param name="character">Caster character.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="spell">Spell definition.</param>
    /// <returns>Casting time.</returns>
    public static CastingTime GetEffectiveCastingTime(Character character, GameContent content, SpellDefinition spell)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(spell);
        var effects = CharacterEffectRules.Derive(character, content);
        return effects.ActionSpellOverrides.Contains(spell.Id)
            ? new CastingTime(ActionType.Action, 1)
            : spell.CastingTime;
    }

    /// <summary>Ensures granted free-cast resources exist in spellcasting state with full uses.</summary>
    /// <param name="character">Character to update.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Updated character with granted free-cast keys initialized.</returns>
    public static Character SyncGrantedResources(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var effects = CharacterEffectRules.Derive(character, content);
        if (effects.FreeCastSpells.Count == 0)
        {
            return character;
        }

        var uses = character.Spellcasting.FreeCastUses is null
            ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, int>(character.Spellcasting.FreeCastUses, StringComparer.OrdinalIgnoreCase);
        var changed = character.Spellcasting.FreeCastUses is null;
        foreach (var grant in effects.FreeCastSpells)
        {
            var key = $"spell:{grant.SpellId}";
            if (!uses.ContainsKey(key))
            {
                uses[key] = 1;
                changed = true;
            }
        }

        return changed
            ? character with { Spellcasting = character.Spellcasting with { FreeCastUses = uses } }
            : character;
    }

    /// <summary>
    /// Checks whether a character has at least one spellcasting class level.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>True when any class level has a spellcasting profile.</returns>
    public static bool IsSpellcaster(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        return GetCasterClasses(character, content).Count > 0;
    }

    /// <summary>
    /// Checks whether a class uses a spellbook based on structured content features.
    /// </summary>
    /// <param name="classDefinition">Class definition.</param>
    /// <returns>True when the class uses a spellbook.</returns>
    public static bool UsesSpellbook(ClassDefinition classDefinition)
    {
        ArgumentNullException.ThrowIfNull(classDefinition);
        return classDefinition.LevelFeatures.Values
            .SelectMany(lf => lf.Features)
            .Any(feature =>
                feature.Id.Contains("spellbook", StringComparison.OrdinalIgnoreCase) ||
                feature.Name.Contains("Spellbook", StringComparison.OrdinalIgnoreCase) ||
                feature.Id.StartsWith("ritual-adept", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(feature.Name, "Ritual Adept", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Checks whether a class uses Pact Magic slots based on structured content invocation tables.
    /// </summary>
    /// <param name="classDefinition">Class definition.</param>
    /// <returns>True for Pact Magic classes.</returns>
    public static bool IsPactMagicClass(ClassDefinition classDefinition)
    {
        ArgumentNullException.ThrowIfNull(classDefinition);
        return classDefinition.Spellcasting?.InvocationsKnownByLevel?.Any(kvp => kvp.Value > 0) == true;
    }

    private static bool IsSpellKnownForClass(Character character, ClassDefinition classDefinition, SpellDefinition spell)
    {
        if (!IsSpellOnClassList(spell, classDefinition))
        {
            return false;
        }

        if (spell.Level == 0)
        {
            return character.Spellcasting.Cantrips.Contains(spell.Id, StringComparer.OrdinalIgnoreCase);
        }

        return character.Spellcasting.PreparedSpells.Contains(spell.Id, StringComparer.OrdinalIgnoreCase) ||
               character.Spellcasting.AlwaysPrepared.Contains(spell.Id, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsSpellOnClassList(SpellDefinition spell, ClassDefinition classDefinition)
        => spell.Classes.Any(c => string.Equals(c, classDefinition.Name, StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(c, classDefinition.Id, StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<ClassDefinition> GetCasterClasses(Character character, GameContent content)
    {
        return character.Progression.ClassLevels
            .Where(kvp => kvp.Value > 0 && content.Classes.TryGetValue(kvp.Key, out var cls) && cls.Spellcasting is not null)
            .Select(kvp => content.Classes[kvp.Key])
            .ToArray();
    }

    private static ClassDefinition? ResolveCasterClass(
        Character character,
        GameContent content,
        string? classId,
        bool required)
    {
        if (!string.IsNullOrWhiteSpace(classId))
        {
            var classDefinition = ResolveClass(content, classId);
            if (classDefinition.Spellcasting is null)
            {
                if (required)
                {
                    throw new InvalidOperationException($"Class '{classDefinition.Id}' is not a spellcasting class.");
                }

                return null;
            }

            return classDefinition;
        }

        var caster = GetCasterClasses(character, content).FirstOrDefault();
        if (caster is null && required)
        {
            throw new InvalidOperationException("Character has no spellcasting class.");
        }

        return caster;
    }

    private static ClassDefinition ResolveClass(GameContent content, string classId)
    {
        if (string.IsNullOrWhiteSpace(classId) || !content.Classes.TryGetValue(classId, out var classDefinition))
        {
            throw new InvalidOperationException($"Unknown class id '{classId}'.");
        }

        return classDefinition;
    }

    private static SpellDefinition ResolveSpell(GameContent content, string spellId)
    {
        if (string.IsNullOrWhiteSpace(spellId) || !content.Spells.TryGetValue(spellId, out var spell))
        {
            throw new InvalidOperationException($"Unknown spell id '{spellId}'.");
        }

        return spell;
    }

    private static int GetClassLevel(Character character, string classId)
        => character.Progression.ClassLevels.TryGetValue(classId, out var level) ? level : 0;

    private static IReadOnlyDictionary<int, int> GetMaxSlots(Character character, GameContent content, string classId)
    {
        var classDefinition = ResolveClass(content, classId);
        var classLevel = GetClassLevel(character, classDefinition.Id);
        if (classDefinition.Spellcasting is null ||
            classLevel <= 0 ||
            !classDefinition.Spellcasting.SpellSlotsByLevel.TryGetValue(classLevel, out var slots))
        {
            return new Dictionary<int, int>();
        }

        return slots.Where(kvp => kvp.Value > 0).ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
    }

    private static IReadOnlyDictionary<int, int> GetAvailableSlots(Character character)
        => character.Spellcasting.SlotsRemaining.Where(kvp => kvp.Value > 0).ToDictionary(kvp => kvp.Key, kvp => kvp.Value);

    private static void ValidateComponents(SpellDefinition spell, SpellCastEnvironment environment, List<string> errors)
    {
        var subtle = environment.Subtle;
        var costedMaterial = spell.Components.Material && IsCostedMaterial(spell.Components.MaterialDescription);
        var requiresVerbal = spell.Components.Verbal && (!subtle || costedMaterial);
        var requiresSomatic = spell.Components.Somatic && (!subtle || costedMaterial);
        var requiresMaterial = spell.Components.Material && (!subtle || costedMaterial);
        if (requiresVerbal && !environment.CanSpeak)
        {
            errors.Add($"Spell '{spell.Id}' requires Verbal components but the caster cannot speak.");
        }

        if ((requiresSomatic || requiresMaterial) && environment.FreeHands < 1)
        {
            errors.Add($"Spell '{spell.Id}' requires a free hand for components.");
        }

        if (requiresMaterial && !environment.HasSpellFocus)
        {
            errors.Add($"Spell '{spell.Id}' requires a material component or spellcasting focus.");
        }
    }

    private static bool IsCostedMaterial(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return false;
        }

        return description.Contains("gp", StringComparison.OrdinalIgnoreCase) ||
               description.Contains("cost", StringComparison.OrdinalIgnoreCase) ||
               description.Contains("consumed", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> GetFreeCastSourceKeys(string spellId, IReadOnlyDictionary<string, int> freeCasts)
    {
        return freeCasts.Keys.Where(key =>
            string.Equals(key, spellId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(key, $"spell:{spellId}", StringComparison.OrdinalIgnoreCase));
    }

    private static void ValidateSpellList(
        GameContent content,
        ClassDefinition classDefinition,
        IReadOnlyList<string> spellIds,
        int? expectedLevel,
        int? maxCount,
        string label)
    {
        if (maxCount.HasValue && spellIds.Count > maxCount.Value)
        {
            throw new InvalidOperationException($"Too many {label}: {spellIds.Count} exceeds limit {maxCount.Value}.");
        }

        if (spellIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != spellIds.Count)
        {
            throw new InvalidOperationException($"Duplicate spell ids in {label}.");
        }

        foreach (var spellId in spellIds)
        {
            var spell = ResolveSpell(content, spellId);
            if (!IsSpellOnClassList(spell, classDefinition))
            {
                throw new InvalidOperationException($"Spell '{spellId}' is not on the {classDefinition.Name} spell list.");
            }

            if (expectedLevel.HasValue && spell.Level != expectedLevel.Value)
            {
                throw new InvalidOperationException($"Spell '{spellId}' must be level {expectedLevel.Value} for {label}.");
            }
        }
    }

    private static void ValidateOptionalSpellIds(GameContent content, IReadOnlyList<string>? spellIds, string label)
    {
        if (spellIds is null)
        {
            return;
        }

        if (spellIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != spellIds.Count)
        {
            throw new InvalidOperationException($"Duplicate spell ids in {label}.");
        }

        foreach (var spellId in spellIds)
        {
            _ = ResolveSpell(content, spellId);
        }
    }

    private static EffectDuration CreateEffectDuration(Duration duration, bool concentration, bool extended = false)
    {
        if (extended && duration.Value > 0)
        {
            if (duration.Type == Engine.Core.Content.DurationType.Round)
            {
                return new EffectDuration(Engine.Core.Domain.DurationType.Rounds, duration.Value * 2, DurationBoundary.RoundTick, concentration);
            }

            var minutes = duration.Type switch
            {
                Engine.Core.Content.DurationType.Minute => duration.Value,
                Engine.Core.Content.DurationType.Hour => duration.Value * 60,
                Engine.Core.Content.DurationType.Day => duration.Value * 24 * 60,
                _ => 0,
            };
            if (minutes > 0)
            {
                var extendedMinutes = Math.Min(24 * 60, minutes * 2);
                return extendedMinutes >= 60 && extendedMinutes % 60 == 0
                    ? new EffectDuration(Engine.Core.Domain.DurationType.Hours, extendedMinutes / 60, DurationBoundary.ExplorationClock, concentration)
                    : new EffectDuration(Engine.Core.Domain.DurationType.Minutes, extendedMinutes, DurationBoundary.ExplorationClock, concentration);
            }
        }

        var type = duration.Type switch
        {
            Engine.Core.Content.DurationType.Instantaneous => Engine.Core.Domain.DurationType.Instantaneous,
            Engine.Core.Content.DurationType.Round => Engine.Core.Domain.DurationType.Rounds,
            Engine.Core.Content.DurationType.Minute => Engine.Core.Domain.DurationType.Minutes,
            Engine.Core.Content.DurationType.Hour => Engine.Core.Domain.DurationType.Hours,
            Engine.Core.Content.DurationType.Day => Engine.Core.Domain.DurationType.Days,
            Engine.Core.Content.DurationType.UntilDispelled => Engine.Core.Domain.DurationType.UntilDispelled,
            Engine.Core.Content.DurationType.UntilTriggered => Engine.Core.Domain.DurationType.UntilTriggered,
            _ => Engine.Core.Domain.DurationType.Special,
        };
        var boundary = type switch
        {
            Engine.Core.Domain.DurationType.Rounds => DurationBoundary.RoundTick,
            Engine.Core.Domain.DurationType.Minutes or Engine.Core.Domain.DurationType.Hours or Engine.Core.Domain.DurationType.Days => DurationBoundary.ExplorationClock,
            _ => DurationBoundary.None,
        };
        return new EffectDuration(type, duration.Value, boundary, concentration);
    }

    private static DiceExpression? ParseDice(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return DiceExpression.Parse(raw.Replace(" ", string.Empty, StringComparison.Ordinal));
    }

    private static DiceExpression? CombineDice(DiceExpression baseDice, DiceExpression scalingDice, int steps)
    {
        if (baseDice.Sides != scalingDice.Sides)
        {
            return baseDice;
        }

        return new DiceExpression(
            baseDice.Count + (scalingDice.Count * steps),
            baseDice.Sides,
            baseDice.Modifier + (scalingDice.Modifier * steps));
    }
}

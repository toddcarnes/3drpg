// <copyright file="SkillRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Stable ids for the 18 built-in SRD skills.</summary>
public static class SkillIds
{
    /// <summary>Acrobatics skill id.</summary>
    public const string Acrobatics = "acrobatics";

    /// <summary>Animal Handling skill id.</summary>
    public const string AnimalHandling = "animal-handling";

    /// <summary>Arcana skill id.</summary>
    public const string Arcana = "arcana";

    /// <summary>Athletics skill id.</summary>
    public const string Athletics = "athletics";

    /// <summary>Deception skill id.</summary>
    public const string Deception = "deception";

    /// <summary>History skill id.</summary>
    public const string History = "history";

    /// <summary>Insight skill id.</summary>
    public const string Insight = "insight";

    /// <summary>Intimidation skill id.</summary>
    public const string Intimidation = "intimidation";

    /// <summary>Investigation skill id.</summary>
    public const string Investigation = "investigation";

    /// <summary>Medicine skill id.</summary>
    public const string Medicine = "medicine";

    /// <summary>Nature skill id.</summary>
    public const string Nature = "nature";

    /// <summary>Perception skill id.</summary>
    public const string Perception = "perception";

    /// <summary>Performance skill id.</summary>
    public const string Performance = "performance";

    /// <summary>Persuasion skill id.</summary>
    public const string Persuasion = "persuasion";

    /// <summary>Religion skill id.</summary>
    public const string Religion = "religion";

    /// <summary>Sleight of Hand skill id.</summary>
    public const string SleightOfHand = "sleight-of-hand";

    /// <summary>Stealth skill id.</summary>
    public const string Stealth = "stealth";

    /// <summary>Survival skill id.</summary>
    public const string Survival = "survival";
}

/// <summary>
/// Definition of a skill, including its default ability mapping.
/// </summary>
/// <param name="Id">Stable skill id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Description of what the skill covers.</param>
/// <param name="DefaultAbility">Default ability used for checks.</param>
/// <param name="BuiltIn">Whether this is one of the immutable built-in SRD skills.</param>
/// <param name="Metadata">Optional author-defined metadata.</param>
public sealed record SkillDefinition(
    string Id,
    string Name,
    string Description,
    Ability DefaultAbility,
    bool BuiltIn = false,
    IReadOnlyDictionary<string, string>? Metadata = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Built-in SRD skill catalog plus ModTool custom-skill extension support.
/// </summary>
public static class SkillCatalog
{
    /// <summary>Gets the 18 built-in SRD skills keyed by stable id.</summary>
    public static IReadOnlyDictionary<string, SkillDefinition> BuiltIn { get; } = CreateBuiltIn();

    /// <summary>
    /// Creates a skill catalog combining built-ins with validated custom skill definitions.
    /// </summary>
    /// <param name="customSkills">Optional custom skill definitions.</param>
    /// <returns>Resolved catalog keyed case-insensitively by skill id.</returns>
    public static IReadOnlyDictionary<string, SkillDefinition> CreateCatalog(IEnumerable<SkillDefinition>? customSkills = null)
    {
        var catalog = new Dictionary<string, SkillDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var skill in BuiltIn.Values)
        {
            catalog[skill.Id] = skill;
        }

        if (customSkills is null)
        {
            return catalog;
        }

        foreach (var skill in customSkills)
        {
            var errors = SkillContentRules.ValidateCustomSkill(skill);
            if (!string.IsNullOrWhiteSpace(skill.Id) && catalog.ContainsKey(skill.Id))
            {
                errors = errors.Concat(new[] { $"Skill id '{skill.Id}' is already defined or duplicated." }).ToList();
            }

            if (errors.Count > 0)
            {
                throw new ArgumentException(string.Join(" ", errors), nameof(customSkills));
            }

            catalog[skill.Id] = skill;
        }

        return catalog;
    }

    /// <summary>
    /// Creates a skill catalog from loaded content skills, validating built-in and custom entries.
    /// </summary>
    /// <param name="skills">Skill definitions loaded from content.</param>
    /// <returns>Resolved catalog keyed case-insensitively by skill id.</returns>
    public static IReadOnlyDictionary<string, SkillDefinition> CreateContentCatalog(IEnumerable<SkillDefinition> skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        var list = skills.ToList();
        var errors = SkillContentRules.ValidateCatalog(list);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", errors), nameof(skills));
        }

        return list.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Resolves a skill id from custom definitions first, then built-ins.
    /// </summary>
    /// <param name="skillId">Skill id.</param>
    /// <param name="customSkills">Optional custom skill definitions.</param>
    /// <returns>Resolved skill definition.</returns>
    public static SkillDefinition Resolve(string skillId, IReadOnlyDictionary<string, SkillDefinition>? customSkills = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(skillId);
        if (customSkills is not null && customSkills.TryGetValue(skillId, out var custom))
        {
            return custom;
        }

        if (BuiltIn.TryGetValue(skillId, out var builtIn))
        {
            return builtIn;
        }

        throw new ArgumentException($"Unknown skill id '{skillId}'.", nameof(skillId));
    }

    private static IReadOnlyDictionary<string, SkillDefinition> CreateBuiltIn()
    {
        var skills = new[]
        {
            new SkillDefinition(SkillIds.Acrobatics, "Acrobatics", "Stay on your feet in tricky situations, such as running across ice or balancing on a rope.", Ability.Dexterity, true),
            new SkillDefinition(SkillIds.AnimalHandling, "Animal Handling", "Calm or train an animal, or get an animal to behave in a certain way.", Ability.Wisdom, true),
            new SkillDefinition(SkillIds.Arcana, "Arcana", "Recall lore about spells, magic items, eldritch symbols, magical traditions, planes of existence, and inhabitants of those planes.", Ability.Intelligence, true),
            new SkillDefinition(SkillIds.Athletics, "Athletics", "Jump farther than normal, stay afloat in rough water, or break something.", Ability.Strength, true),
            new SkillDefinition(SkillIds.Deception, "Deception", "Tell a believable lie or mislead someone.", Ability.Charisma, true),
            new SkillDefinition(SkillIds.History, "History", "Recall lore about historical events, legendary people, ancient kingdoms, past disputes, recent wars, and lost civilizations.", Ability.Intelligence, true),
            new SkillDefinition(SkillIds.Insight, "Insight", "Determine whether a creature is lying, understand its intentions, or assess a situation.", Ability.Wisdom, true),
            new SkillDefinition(SkillIds.Intimidation, "Intimidation", "Inspire fear or hostility in a creature.", Ability.Charisma, true),
            new SkillDefinition(SkillIds.Investigation, "Investigation", "Find obscure information in books, or deduce how something works from clues.", Ability.Intelligence, true),
            new SkillDefinition(SkillIds.Medicine, "Medicine", "Stabilize a dying creature or diagnose an illness.", Ability.Wisdom, true),
            new SkillDefinition(SkillIds.Nature, "Nature", "Recall lore about terrain, plants, animals, weather, and natural cycles.", Ability.Intelligence, true),
            new SkillDefinition(SkillIds.Perception, "Perception", "Notice things in your environment, such as a hidden creature or a trap.", Ability.Wisdom, true),
            new SkillDefinition(SkillIds.Performance, "Performance", "Delight an audience with music, dance, acting, storytelling, or some other form of entertainment.", Ability.Charisma, true),
            new SkillDefinition(SkillIds.Persuasion, "Persuasion", "Convince someone to do something or believe something through tact, social graces, or good nature.", Ability.Charisma, true),
            new SkillDefinition(SkillIds.Religion, "Religion", "Recall lore about deities, rites, prayers, religious hierarchies, holy symbols, and practices of secret cults.", Ability.Intelligence, true),
            new SkillDefinition(SkillIds.SleightOfHand, "Sleight of Hand", "Perform acrobatic feats of legerdemain, such as picking a pocket or planting an object on someone.", Ability.Dexterity, true),
            new SkillDefinition(SkillIds.Stealth, "Stealth", "Slip away from notice by moving quietly and hiding behind things.", Ability.Dexterity, true),
            new SkillDefinition(SkillIds.Survival, "Survival", "Follow tracks, forage, find a trail, or avoid natural hazards.", Ability.Wisdom, true),
        };

        return skills.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase);
    }
}

/// <summary>Kinds of proficiency grants.</summary>
public enum ProficiencyKind
{
    /// <summary>Skill proficiency.</summary>
    Skill,

    /// <summary>Tool proficiency.</summary>
    Tool,

    /// <summary>Saving throw proficiency.</summary>
    SavingThrow,

    /// <summary>Weapon proficiency (category or specific weapon id).</summary>
    Weapon,

    /// <summary>Armor or shield training (Light, Medium, Heavy, Shields).</summary>
    Armor,
}

/// <summary>
/// A canonical proficiency grant from a class, background, species, feat, or item.
/// </summary>
/// <param name="Kind">Proficiency kind.</param>
/// <param name="Id">Skill/tool id or ability name.</param>
/// <param name="Source">Grant source identifier.</param>
/// <param name="GrantsExpertise">Whether the grant also confers Expertise.</param>
public sealed record ProficiencyGrant(
    ProficiencyKind Kind,
    string Id,
    string Source,
    bool GrantsExpertise = false);

/// <summary>
/// Derived, non-stacking proficiency/expertise sets.
/// </summary>
/// <param name="Skills">Proficient skill ids.</param>
/// <param name="ExpertiseSkills">Skill ids with doubled proficiency bonus.</param>
/// <param name="Tools">Proficient tool ids.</param>
/// <param name="ExpertiseTools">Tool ids with doubled proficiency bonus.</param>
/// <param name="SavingThrows">Proficient saving throws.</param>
public sealed record DerivedProficiencies(
    IReadOnlySet<string> Skills,
    IReadOnlySet<string> ExpertiseSkills,
    IReadOnlySet<string> Tools,
    IReadOnlySet<string> ExpertiseTools,
    IReadOnlySet<Ability> SavingThrows)
{
    /// <summary>Gets weapon proficiency entries (categories or weapon ids).</summary>
    public IReadOnlySet<string> Weapons { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets armor training entries (Light, Medium, Heavy, Shields).</summary>
    public IReadOnlySet<string> Armor { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets empty derived proficiencies.</summary>
    public static DerivedProficiencies Empty { get; } = new(
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        new HashSet<Ability>());
}

/// <summary>Kinds of d20 checks resolved by SkillRules.</summary>
public enum CheckKind
{
    /// <summary>Plain ability check.</summary>
    Ability,

    /// <summary>Skill check.</summary>
    Skill,

    /// <summary>Tool check.</summary>
    Tool,

    /// <summary>Saving throw.</summary>
    SavingThrow,
}

/// <summary>
/// Context needed to resolve ability/skill/tool checks and saving throws.
/// </summary>
/// <param name="AbilityScores">Character ability scores.</param>
/// <param name="Level">Total character level (1-20).</param>
/// <param name="Proficiencies">Derived proficiencies/expertise.</param>
/// <param name="CustomSkills">Optional ModTool custom skill definitions.</param>
/// <param name="ReliableTalent">Whether proficient checks treat d20 rolls of 9 or lower as 10.</param>
/// <param name="IndomitableMightStrength">Optional Strength score floor for Strength checks and saves (Indomitable Might).</param>
public sealed record CheckContext(
    AbilityScores AbilityScores,
    int Level,
    DerivedProficiencies Proficiencies,
    IReadOnlyDictionary<string, SkillDefinition>? CustomSkills = null,
    bool ReliableTalent = false,
    int? IndomitableMightStrength = null);

/// <summary>
/// Structured result of a d20 ability, skill, tool, or saving throw check.
/// </summary>
/// <param name="Kind">Check kind.</param>
/// <param name="Ability">Ability used.</param>
/// <param name="SkillId">Skill id when applicable.</param>
/// <param name="ToolId">Tool id when applicable.</param>
/// <param name="NaturalRoll">Selected natural d20 value.</param>
/// <param name="Total">Total after modifiers.</param>
/// <param name="Dc">Target difficulty class.</param>
/// <param name="Success">Whether total meets DC.</param>
/// <param name="Advantage">Advantage state used.</param>
/// <param name="AppliedBonus">Sum of all applied static modifiers.</param>
/// <param name="Modifiers">Modifier summary including sources.</param>
/// <param name="NextRngState">Updated deterministic RNG state.</param>
public sealed record CheckResult(
    CheckKind Kind,
    Ability Ability,
    string? SkillId,
    string? ToolId,
    int NaturalRoll,
    int Total,
    int Dc,
    bool Success,
    AdvantageState Advantage,
    int AppliedBonus,
    ModifierSummary Modifiers,
    RngState NextRngState);

/// <summary>Outcome of a contested check.</summary>
public enum ContestOutcome
{
    /// <summary>First creature wins.</summary>
    FirstWins,

    /// <summary>Second creature wins.</summary>
    SecondWins,

    /// <summary>Tie leaves the situation unchanged.</summary>
    Tie,
}

/// <summary>Result of an explicit contested check helper.</summary>
/// <param name="Outcome">Contest outcome.</param>
/// <param name="First">First check result.</param>
/// <param name="Second">Second check result.</param>
public sealed record ContestResult(ContestOutcome Outcome, CheckResult First, CheckResult Second);

/// <summary>
/// Pure SRD 5.2.1 ability, skill, tool, saving throw, and passive check rules.
/// </summary>
public static class SkillRules
{
    /// <summary>
    /// Derives non-stacking proficiency and expertise sets from canonical grants.
    /// </summary>
    /// <param name="grants">Canonical proficiency grants.</param>
    /// <returns>Derived proficiency sets.</returns>
    public static DerivedProficiencies DeriveProficiencies(IEnumerable<ProficiencyGrant> grants)
    {
        ArgumentNullException.ThrowIfNull(grants);
        var skills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tools = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var savingThrows = new HashSet<Ability>();
        var weapons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var armor = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var expertiseSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var expertiseTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var grant in grants)
        {
            switch (grant.Kind)
            {
                case ProficiencyKind.Skill:
                    if (grant.GrantsExpertise)
                    {
                        expertiseSkills.Add(grant.Id);
                    }
                    else
                    {
                        skills.Add(grant.Id);
                    }

                    break;
                case ProficiencyKind.Tool:
                    if (grant.GrantsExpertise)
                    {
                        expertiseTools.Add(grant.Id);
                    }
                    else
                    {
                        tools.Add(grant.Id);
                    }

                    break;
                case ProficiencyKind.SavingThrow:
                    if (Enum.TryParse<Ability>(grant.Id, true, out var ability))
                    {
                        savingThrows.Add(ability);
                    }

                    break;
                case ProficiencyKind.Weapon:
                    weapons.Add(grant.Id);
                    break;
                case ProficiencyKind.Armor:
                    armor.Add(grant.Id);
                    break;
            }
        }

        // Expertise requires proficiency in the same skill/tool.
        expertiseSkills.IntersectWith(skills);
        expertiseTools.IntersectWith(tools);
        return new DerivedProficiencies(skills, expertiseSkills, tools, expertiseTools, savingThrows)
        {
            Weapons = weapons,
            Armor = armor,
        };
    }

    /// <summary>
    /// Checks whether a creature's derived proficiencies include proficiency with the given weapon item.
    /// </summary>
    /// <param name="proficiencies">Derived proficiencies.</param>
    /// <param name="item">Weapon item definition.</param>
    /// <returns>True when proficient with the weapon.</returns>
    public static bool IsProficientWithWeapon(DerivedProficiencies proficiencies, Engine.Core.Content.ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(proficiencies);
        ArgumentNullException.ThrowIfNull(item);
        var weapon = item.Mechanics?.Weapon;
        if (weapon is null)
        {
            return false;
        }

        var isSimple = weapon.Category.StartsWith("Simple", StringComparison.OrdinalIgnoreCase);
        var isMartial = weapon.Category.StartsWith("Martial", StringComparison.OrdinalIgnoreCase);
        var props = weapon.Properties ?? Array.Empty<Engine.Core.Content.WeaponProperty>();

        foreach (var prof in proficiencies.Weapons)
        {
            if (string.Equals(prof, item.Id, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(prof, item.Name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(prof, "Simple weapons", StringComparison.OrdinalIgnoreCase) && isSimple)
            {
                return true;
            }

            if (string.Equals(prof, "Martial weapons", StringComparison.OrdinalIgnoreCase) && isMartial)
            {
                return true;
            }

            if (isMartial &&
                prof.Contains("Finesse", StringComparison.OrdinalIgnoreCase) &&
                props.Contains(Engine.Core.Content.WeaponProperty.Finesse))
            {
                return true;
            }

            if (isMartial &&
                prof.Contains("Light", StringComparison.OrdinalIgnoreCase) &&
                props.Contains(Engine.Core.Content.WeaponProperty.Light))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks whether a creature's derived proficiencies include training with the given armor or shield item.
    /// </summary>
    /// <param name="proficiencies">Derived proficiencies.</param>
    /// <param name="item">Armor or shield item definition.</param>
    /// <returns>True when trained in the armor category.</returns>
    public static bool HasArmorTraining(DerivedProficiencies proficiencies, Engine.Core.Content.ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(proficiencies);
        ArgumentNullException.ThrowIfNull(item);
        var armorType = item.Mechanics?.Armor?.ArmorType ?? item.Properties?.ArmorType?.ToString();
        if (string.IsNullOrWhiteSpace(armorType))
        {
            return false;
        }

        if (string.Equals(armorType, "Shield", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(armorType, "Shields", StringComparison.OrdinalIgnoreCase))
        {
            return proficiencies.Armor.Contains("Shields") || proficiencies.Armor.Contains("Shield");
        }

        return proficiencies.Armor.Contains(armorType);
    }

    /// <summary>Resolves a plain ability check.</summary>
    /// <param name="context">Check context.</param>
    /// <param name="ability">Ability used.</param>
    /// <param name="dc">Difficulty class.</param>
    /// <param name="modifiers">Circumstantial modifiers/advantage.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Structured check result.</returns>
    public static CheckResult RollAbilityCheck(
        CheckContext context,
        Ability ability,
        int dc,
        IEnumerable<ModifierContribution>? modifiers,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(context);
        var summary = ModifierRules.Summarize(modifiers ?? Array.Empty<ModifierContribution>());
        var bonus = context.AbilityScores.Modifier(ability) + summary.TotalBonus;
        return Roll(context, CheckKind.Ability, ability, null, null, bonus, summary, dc, rng);
    }

    /// <summary>Resolves a saving throw.</summary>
    /// <param name="context">Check context.</param>
    /// <param name="ability">Saving throw ability.</param>
    /// <param name="dc">Difficulty class.</param>
    /// <param name="modifiers">Circumstantial modifiers/advantage.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Structured check result.</returns>
    public static CheckResult RollSavingThrow(
        CheckContext context,
        Ability ability,
        int dc,
        IEnumerable<ModifierContribution>? modifiers,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(context);
        var summary = ModifierRules.Summarize(modifiers ?? Array.Empty<ModifierContribution>());
        var proficiencyBonus = context.Proficiencies.SavingThrows.Contains(ability)
            ? ProficiencyBonus.ForLevel(context.Level)
            : 0;
        var bonus = context.AbilityScores.Modifier(ability) + proficiencyBonus + summary.TotalBonus;
        return Roll(context, CheckKind.SavingThrow, ability, null, null, bonus, summary, dc, rng);
    }

    /// <summary>Resolves a skill check, with optional ability override.</summary>
    /// <param name="context">Check context.</param>
    /// <param name="skillId">Skill id (built-in or custom).</param>
    /// <param name="dc">Difficulty class.</param>
    /// <param name="modifiers">Circumstantial modifiers/advantage.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <param name="abilityOverride">Optional ability override for the check.</param>
    /// <returns>Structured check result.</returns>
    public static CheckResult RollSkillCheck(
        CheckContext context,
        string skillId,
        int dc,
        IEnumerable<ModifierContribution>? modifiers,
        RngState rng,
        Ability? abilityOverride = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var definition = SkillCatalog.Resolve(skillId, context.CustomSkills);
        var ability = abilityOverride ?? definition.DefaultAbility;
        var summary = ModifierRules.Summarize(modifiers ?? Array.Empty<ModifierContribution>());
        var proficient = Contains(context.Proficiencies.Skills, definition.Id);
        var expertise = proficient && Contains(context.Proficiencies.ExpertiseSkills, definition.Id);
        var proficiencyBonus = proficient ? ProficiencyBonus.ForLevel(context.Level) * (expertise ? 2 : 1) : 0;
        var bonus = context.AbilityScores.Modifier(ability) + proficiencyBonus + summary.TotalBonus;
        return Roll(context, CheckKind.Skill, ability, definition.Id, null, bonus, summary, dc, rng, proficient);
    }

    /// <summary>Resolves a tool check.</summary>
    /// <param name="context">Check context.</param>
    /// <param name="ability">Ability used for the tool check.</param>
    /// <param name="toolId">Tool id.</param>
    /// <param name="dc">Difficulty class.</param>
    /// <param name="modifiers">Circumstantial modifiers/advantage.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Structured check result.</returns>
    public static CheckResult RollToolCheck(
        CheckContext context,
        Ability ability,
        string toolId,
        int dc,
        IEnumerable<ModifierContribution>? modifiers,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        var summary = ModifierRules.Summarize(modifiers ?? Array.Empty<ModifierContribution>());
        var proficient = Contains(context.Proficiencies.Tools, toolId);
        var expertise = proficient && Contains(context.Proficiencies.ExpertiseTools, toolId);
        var proficiencyBonus = proficient ? ProficiencyBonus.ForLevel(context.Level) * (expertise ? 2 : 1) : 0;
        var bonus = context.AbilityScores.Modifier(ability) + proficiencyBonus + summary.TotalBonus;
        return Roll(context, CheckKind.Tool, ability, null, toolId, bonus, summary, dc, rng, proficient);
    }

    /// <summary>Gets a passive score for an ability/skill/tool check.</summary>
    /// <param name="context">Check context.</param>
    /// <param name="kind">Check kind.</param>
    /// <param name="ability">Base ability (overridden by skill default when applicable).</param>
    /// <param name="skillId">Skill id for skill checks.</param>
    /// <param name="toolId">Tool id for tool checks.</param>
    /// <param name="modifiers">Circumstantial modifiers/advantage.</param>
    /// <returns>Passive score (10 + bonus, +/-5 for advantage/disadvantage).</returns>
    public static int GetPassiveScore(
        CheckContext context,
        CheckKind kind,
        Ability ability,
        string? skillId = null,
        string? toolId = null,
        IEnumerable<ModifierContribution>? modifiers = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        var summary = ModifierRules.Summarize(modifiers ?? Array.Empty<ModifierContribution>());
        int bonus;
        switch (kind)
        {
            case CheckKind.Skill:
                ArgumentException.ThrowIfNullOrWhiteSpace(skillId);
                var skill = SkillCatalog.Resolve(skillId!, context.CustomSkills);
                var skillAbility = skill.DefaultAbility;
                var skillProf = Contains(context.Proficiencies.Skills, skill.Id);
                var skillExp = skillProf && Contains(context.Proficiencies.ExpertiseSkills, skill.Id);
                var skillPb = skillProf ? ProficiencyBonus.ForLevel(context.Level) * (skillExp ? 2 : 1) : 0;
                bonus = context.AbilityScores.Modifier(skillAbility) + skillPb + summary.TotalBonus;
                break;
            case CheckKind.Tool:
                ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
                var toolProf = Contains(context.Proficiencies.Tools, toolId!);
                var toolExp = toolProf && Contains(context.Proficiencies.ExpertiseTools, toolId!);
                var toolPb = toolProf ? ProficiencyBonus.ForLevel(context.Level) * (toolExp ? 2 : 1) : 0;
                bonus = context.AbilityScores.Modifier(ability) + toolPb + summary.TotalBonus;
                break;
            case CheckKind.SavingThrow:
                var savePb = context.Proficiencies.SavingThrows.Contains(ability) ? ProficiencyBonus.ForLevel(context.Level) : 0;
                bonus = context.AbilityScores.Modifier(ability) + savePb + summary.TotalBonus;
                break;
            default:
                bonus = context.AbilityScores.Modifier(ability) + summary.TotalBonus;
                break;
        }

        var advantageAdjustment = summary.Advantage switch
        {
            AdvantageState.Advantage => 5,
            AdvantageState.Disadvantage => -5,
            _ => 0,
        };
        return 10 + bonus + advantageAdjustment;
    }

    /// <summary>Gets a passive skill score.</summary>
    /// <param name="context">Check context.</param>
    /// <param name="skillId">Skill id.</param>
    /// <param name="modifiers">Circumstantial modifiers/advantage.</param>
    /// <returns>Passive skill score.</returns>
    public static int GetPassiveSkill(CheckContext context, string skillId, IEnumerable<ModifierContribution>? modifiers = null)
        => GetPassiveScore(context, CheckKind.Skill, Ability.Wisdom, skillId, null, modifiers);

    /// <summary>Gets Passive Perception (10 + Wisdom (Perception) bonus, +/-5 for adv/dis).</summary>
    /// <param name="context">Check context.</param>
    /// <param name="modifiers">Circumstantial modifiers/advantage.</param>
    /// <returns>Passive Perception.</returns>
    public static int GetPassivePerception(CheckContext context, IEnumerable<ModifierContribution>? modifiers = null)
        => GetPassiveScore(context, CheckKind.Skill, Ability.Wisdom, SkillIds.Perception, null, modifiers);

    /// <summary>Resolves an explicit contested check helper; ties leave the situation unchanged.</summary>
    /// <param name="first">First check result.</param>
    /// <param name="second">Second check result.</param>
    /// <returns>Contest result.</returns>
    public static ContestResult ResolveContest(CheckResult first, CheckResult second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var outcome = first.Total == second.Total
            ? ContestOutcome.Tie
            : first.Total > second.Total ? ContestOutcome.FirstWins : ContestOutcome.SecondWins;
        return new ContestResult(outcome, first, second);
    }

    private static CheckResult Roll(
        CheckContext context,
        CheckKind kind,
        Ability ability,
        string? skillId,
        string? toolId,
        int bonus,
        ModifierSummary summary,
        int dc,
        RngState rng,
        bool proficientForReliableTalent = false)
    {
        var (roll, next) = rng.RollD20(summary.Advantage);
        var natural = roll.Rolls[0];
        if (context.ReliableTalent && proficientForReliableTalent && natural < 10)
        {
            natural = 10;
        }

        var total = natural + bonus;
        if (context.IndomitableMightStrength is { } strengthFloor && ability == Ability.Strength && kind is not CheckKind.Tool)
        {
            total = Math.Max(total, strengthFloor);
        }

        return new CheckResult(kind, ability, skillId, toolId, natural, total, dc, total >= dc, summary.Advantage, bonus, summary, next);
    }

    private static bool Contains(IReadOnlySet<string> set, string id)
        => set.Contains(id) || set.Any(item => string.Equals(item, id, StringComparison.OrdinalIgnoreCase));
}

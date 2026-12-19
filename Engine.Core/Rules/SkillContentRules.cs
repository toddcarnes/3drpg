// <copyright file="SkillContentRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Domain;

/// <summary>
/// Validation and authoring rules for built-in and custom skill content.
/// </summary>
public static class SkillContentRules
{
    /// <summary>
    /// Checks whether a skill id uses the normalized lowercase kebab-case format.
    /// </summary>
    /// <param name="id">Skill id to check.</param>
    /// <returns>True when the id is valid.</returns>
    public static bool IsValidSkillId(string? id)
    {
        if (string.IsNullOrEmpty(id) || id[0] < 'a' || id[0] > 'z')
        {
            return false;
        }

        var previousHyphen = false;
        foreach (var ch in id)
        {
            if (ch == '-')
            {
                if (previousHyphen)
                {
                    return false;
                }

                previousHyphen = true;
                continue;
            }

            if (!((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')))
            {
                return false;
            }

            previousHyphen = false;
        }

        return !previousHyphen;
    }

    /// <summary>
    /// Creates a validated custom skill definition for ModTool/custom content packs.
    /// </summary>
    /// <param name="id">Stable lowercase kebab-case skill id.</param>
    /// <param name="name">Display name.</param>
    /// <param name="defaultAbility">Default ability used for checks.</param>
    /// <param name="description">Description of what the skill covers.</param>
    /// <param name="metadata">Optional author-defined metadata.</param>
    /// <returns>New custom skill definition.</returns>
    public static SkillDefinition CreateCustomSkill(
        string id,
        string name,
        Ability defaultAbility,
        string description,
        IReadOnlyDictionary<string, string>? metadata = null)
    {
        var skill = new SkillDefinition(id, name, description, defaultAbility, BuiltIn: false, metadata);
        var errors = ValidateCustomSkill(skill);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", errors), nameof(id));
        }

        return skill;
    }

    /// <summary>
    /// Updates a custom skill definition while preserving built-in SRD skills as immutable.
    /// </summary>
    /// <param name="existing">Existing skill definition being edited.</param>
    /// <param name="name">Updated display name.</param>
    /// <param name="defaultAbility">Updated default ability.</param>
    /// <param name="description">Updated description.</param>
    /// <param name="metadata">Updated optional metadata.</param>
    /// <returns>Updated custom skill definition.</returns>
    public static SkillDefinition UpdateCustomSkill(
        SkillDefinition existing,
        string name,
        Ability defaultAbility,
        string description,
        IReadOnlyDictionary<string, string>? metadata = null)
    {
        ArgumentNullException.ThrowIfNull(existing);
        if (existing.BuiltIn || SkillCatalog.BuiltIn.ContainsKey(existing.Id))
        {
            throw new InvalidOperationException($"Built-in skill '{existing.Id}' is immutable and cannot be edited.");
        }

        var updated = existing with
        {
            Name = name,
            Description = description,
            DefaultAbility = defaultAbility,
            Metadata = metadata,
        };
        var errors = ValidateCustomSkill(updated, ignoreId: existing.Id);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", errors), nameof(existing));
        }

        return updated;
    }

    /// <summary>
    /// Validates a custom skill definition, including reserved built-in id collisions.
    /// </summary>
    /// <param name="skill">Skill definition to validate.</param>
    /// <param name="existing">Existing skills to check duplicate ids against.</param>
    /// <param name="ignoreId">Optional id to ignore when validating an update of itself.</param>
    /// <returns>Validation errors; empty when valid.</returns>
    public static IReadOnlyList<string> ValidateCustomSkill(
        SkillDefinition skill,
        IEnumerable<SkillDefinition>? existing = null,
        string? ignoreId = null)
    {
        ArgumentNullException.ThrowIfNull(skill);
        var errors = new List<string>();
        if (!IsValidSkillId(skill.Id))
        {
            errors.Add($"Skill id '{skill.Id}' must be lowercase kebab-case.");
        }

        if (string.IsNullOrWhiteSpace(skill.Name))
        {
            errors.Add($"Skill '{skill.Id}' requires a non-empty name.");
        }

        if (string.IsNullOrWhiteSpace(skill.Description))
        {
            errors.Add($"Skill '{skill.Id}' requires a non-empty description.");
        }

        if (skill.BuiltIn)
        {
            errors.Add($"Custom skill '{skill.Id}' cannot claim built-in status.");
        }

        if (!string.IsNullOrWhiteSpace(skill.Id) && SkillCatalog.BuiltIn.ContainsKey(skill.Id))
        {
            errors.Add($"Skill id '{skill.Id}' is reserved by the built-in SRD skill catalog.");
        }

        if (skill.Metadata is not null && skill.Metadata.Keys.Any(string.IsNullOrWhiteSpace))
        {
            errors.Add($"Skill '{skill.Id}' metadata keys must be non-empty.");
        }

        if (existing is not null)
        {
            foreach (var other in existing)
            {
                if (string.Equals(other.Id, skill.Id, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(other.Id, ignoreId, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Skill id '{skill.Id}' collides with existing skill '{other.Id}'.");
                }
            }
        }

        return errors;
    }

    /// <summary>
    /// Validates a complete skill catalog for a content set or mod pack.
    /// </summary>
    /// <param name="skills">Skill definitions in the content set.</param>
    /// <returns>Validation errors; empty when valid.</returns>
    public static IReadOnlyList<string> ValidateCatalog(IEnumerable<SkillDefinition> skills)
    {
        ArgumentNullException.ThrowIfNull(skills);
        var errors = new List<string>();
        var list = skills.ToList();
        foreach (var group in list.GroupBy(s => s.Id, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            errors.Add($"Duplicate skill id '{group.Key}'.");
        }

        var byId = new Dictionary<string, SkillDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var skill in list)
        {
            byId.TryAdd(skill.Id, skill);
        }

        foreach (var builtIn in SkillCatalog.BuiltIn.Values)
        {
            if (!byId.TryGetValue(builtIn.Id, out var loaded))
            {
                errors.Add($"Built-in skill '{builtIn.Id}' is missing from content.");
                continue;
            }

            if (!loaded.BuiltIn)
            {
                errors.Add($"Built-in skill '{builtIn.Id}' must be marked builtIn.");
            }

            if (!string.Equals(loaded.Name, builtIn.Name, StringComparison.Ordinal))
            {
                errors.Add($"Built-in skill '{builtIn.Id}' name must match '{builtIn.Name}'.");
            }

            if (loaded.DefaultAbility != builtIn.DefaultAbility)
            {
                errors.Add($"Built-in skill '{builtIn.Id}' default ability must be {builtIn.DefaultAbility}.");
            }
        }

        foreach (var skill in list.Where(s => !SkillCatalog.BuiltIn.ContainsKey(s.Id)))
        {
            errors.AddRange(ValidateCustomSkill(skill, list.Where(other => !string.Equals(other.Id, skill.Id, StringComparison.OrdinalIgnoreCase))));
        }

        return errors;
    }
}

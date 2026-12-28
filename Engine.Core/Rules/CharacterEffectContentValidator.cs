// <copyright file="CharacterEffectContentValidator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;

/// <summary>
/// Validates character-facing effect tokens (class/subclass features, backgrounds, feats, species traits,
/// and option definitions) against the engine's recognized token catalog (audit #114, ADR 0041).
/// </summary>
public static class CharacterEffectContentValidator
{
    private static readonly HashSet<string> KnownKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        // Implemented passive/modifier tokens consumed by CharacterEffectRules.
        "ability-score-increase",
        "ac",
        "advantage",
        "always-prepared",
        "always-prepared-at-level",
        "at-will",
        "attack-bonus",
        "cantrip-damage-temp-hp",
        "damage-bonus",
        "damage-die-min",
        "darkvision",
        "deferred",
        "disadvantage",
        "extra-attack",
        "extra-damage",
        "fly-speed",
        "free-cast",
        "free-cast-source",
        "grant-armor",
        "grant-feat",
        "grant-weapon",
        "granted-cantrip",
        "horde-breaker",
        "immunity",
        "initiative",
        "initiative-proficiency",
        "innate",
        "light-weapon-bonus-attack-ability-damage",
        "maximize-temp-hp",
        "multiattack-defense",
        "opportunity-attack-disadvantage",
        "pact-weapon",
        "passive",
        "pact-weapon-extra-attacks",
        "resistance",
        "save",
        "save-dc",
        "see-in-darkness",
        "skill-bonus",
        "speed",
        "spell-attack",
        "spell-casting-time",
        "spell-damage-bonus",
        "spell-push-on-hit",
        "spell-range-bonus",
        "spellbook-add",
        "spellbook-add-per-slot-level",
        "swim-speed",
        "truesight",
        "unarmored-defense",
        "water-breathing",
        "weapon-damage-reroll",
        "weapon-hit-bonus",
        "weapon-hit-bonus-upgrade",

        // Descriptor/feature-runtime markers consumed by creation, progression, or active subsystems.
        "condition",
        "condition-removal",
        "consume",
        "fighting-style",
        "familiar",
        "familiar-enhancement",
        "gaze-of-two-minds",
        "healing",
        "invocation",
        "metamagic",
        "pact-tome",
        "pact-weapon-hit",
        "prepared-spell-lists",
        "rest-swap",
        "sorcery-cost",
        "spells",
        "spellcasting-ability",
        "ward",
        "weapon-mastery",

        // Audited and explicitly deferred in ADR 0041.
        "bardic-inspiration",
        "bypass-damage-resistance",
        "cantrips",
        "channel-divinity",
        "extra-action",
        "grapple-on-hit",
        "initiative-swap",
        "inspiration-or-reroll",
        "invisibility-in-dim-light-or-darkness",
        "level1-spell",
        "miss-reroll-or-critical",
        "rage",
        "resource-recovery",
        "restrain",
        "skill-or-tool-proficiency",
        "teleport",
        "wild-shape",
    };

    /// <summary>Validates all character-facing effect tokens in loaded content.</summary>
    /// <param name="content">Composed game content.</param>
    /// <returns>Validation errors; empty when every token is recognized.</returns>
    public static IReadOnlyList<string> Validate(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void CheckToken(string context, string? rawToken)
        {
            if (string.IsNullOrWhiteSpace(rawToken))
            {
                errors.Add($"{context}: empty effect token.");
                return;
            }

            var token = rawToken.Trim();
            var key = $"{context}|{token}";
            if (!seen.Add(key))
            {
                return;
            }

            var parts = token.Split(':');
            var kind = parts[0];
            if (!KnownKinds.Contains(kind))
            {
                errors.Add($"{context}: unrecognized effect token '{token}'.");
                return;
            }

            if (string.Equals(kind, "extra-damage", StringComparison.OrdinalIgnoreCase) &&
                (parts.Length < 2 || !string.Equals(parts[1], "sneak-attack", StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add($"{context}: unsupported extra-damage variant in '{token}' (expected extra-damage:sneak-attack).");
            }
            else if (string.Equals(kind, "damage-die-min", StringComparison.OrdinalIgnoreCase) &&
                     (parts.Length < 3 ||
                      !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var minimum) ||
                      minimum < 1 ||
                      string.IsNullOrWhiteSpace(parts[2])))
            {
                errors.Add($"{context}: invalid damage-die-min token '{token}' (expected damage-die-min:<minimum>:<scope>).");
            }
        }

        void CheckChoiceSpec(string context, ChoiceSpec? spec)
        {
            if (spec is null)
            {
                return;
            }

            if (spec.Options is null)
            {
                return;
            }

            foreach (var option in spec.Options)
            {
                var optionContext = $"{context}/option '{option.Id}'";
                foreach (var effect in option.Effects ?? Array.Empty<string>())
                {
                    CheckToken(optionContext, effect);
                }

                foreach (var effect in option.Mechanics?.Effects ?? Array.Empty<string>())
                {
                    CheckToken(optionContext, effect);
                }

                foreach (var sub in option.SubChoices ?? Array.Empty<ChoiceSpec>())
                {
                    CheckChoiceSpec(optionContext, sub);
                }
            }
        }

        void CheckMechanics(string context, ClassFeatureMechanics? mechanics)
        {
            if (mechanics is null)
            {
                return;
            }

            foreach (var effect in mechanics.Effects ?? Array.Empty<string>())
            {
                CheckToken(context, effect);
            }

            CheckChoiceSpec(context, mechanics.ChoiceSpec);
            foreach (var spec in mechanics.ChoiceSpecs ?? Array.Empty<ChoiceSpec>())
            {
                CheckChoiceSpec(context, spec);
            }
        }

        void CheckOptionSet(string context, IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>? sets)
        {
            if (sets is null)
            {
                return;
            }

            foreach (var pair in sets.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                foreach (var option in pair.Value)
                {
                    var optionContext = $"{context}/optionSet '{pair.Key}'/option '{option.Id}'";
                    foreach (var effect in option.Effects ?? Array.Empty<string>())
                    {
                        CheckToken(optionContext, effect);
                    }

                    foreach (var effect in option.Mechanics?.Effects ?? Array.Empty<string>())
                    {
                        CheckToken(optionContext, effect);
                    }

                    foreach (var sub in option.SubChoices ?? Array.Empty<ChoiceSpec>())
                    {
                        CheckChoiceSpec(optionContext, sub);
                    }
                }
            }
        }

        foreach (var cls in content.Classes.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            foreach (var level in cls.LevelFeatures.Values.OrderBy(l => l.Level))
            {
                foreach (var feature in level.Features)
                {
                    CheckMechanics($"class '{cls.Id}'/feature '{feature.Id}'", feature.Mechanics);
                }
            }

            CheckOptionSet($"class '{cls.Id}'", cls.ChoiceOptionSets);
            foreach (var subclass in cls.Subclasses ?? Array.Empty<SubclassDefinition>())
            {
                foreach (var level in subclass.LevelFeatures.Values.OrderBy(l => l.Level))
                {
                    foreach (var feature in level.Features)
                    {
                        CheckMechanics($"class '{cls.Id}'/subclass '{subclass.Id}'/feature '{feature.Id}'", feature.Mechanics);
                    }
                }

                CheckOptionSet($"class '{cls.Id}'/subclass '{subclass.Id}'", subclass.ChoiceOptionSets);
            }
        }

        foreach (var feat in content.Feats.Values.OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            foreach (var benefit in feat.Benefits)
            {
                CheckMechanics($"feat '{feat.Id}'/benefit '{benefit.Id}'", benefit.Mechanics);
            }
        }

        foreach (var background in content.Backgrounds.Values.OrderBy(b => b.Id, StringComparer.Ordinal))
        {
            CheckMechanics($"background '{background.Id}'/feature '{background.Feature.Id}'", background.Feature.Mechanics);
        }

        foreach (var species in content.Species.Values.OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            foreach (var trait in species.Traits)
            {
                foreach (var effect in trait.Mechanics?.Effects ?? Array.Empty<string>())
                {
                    CheckToken($"species '{species.Id}'/trait '{trait.Id}'", effect);
                }

                CheckChoiceSpec($"species '{species.Id}'/trait '{trait.Id}'", trait.Mechanics?.ChoiceSpec);
                foreach (var spec in trait.Mechanics?.ChoiceSpecs ?? Array.Empty<ChoiceSpec>())
                {
                    CheckChoiceSpec($"species '{species.Id}'/trait '{trait.Id}'", spec);
                }
            }

            foreach (var lineage in species.Lineages ?? Array.Empty<LineageDefinition>())
            {
                foreach (var trait in lineage.Traits)
                {
                    foreach (var effect in trait.Mechanics?.Effects ?? Array.Empty<string>())
                    {
                        CheckToken($"species '{species.Id}'/lineage '{lineage.Id}'/trait '{trait.Id}'", effect);
                    }

                    CheckChoiceSpec($"species '{species.Id}'/lineage '{lineage.Id}'/trait '{trait.Id}'", trait.Mechanics?.ChoiceSpec);
                    foreach (var spec in trait.Mechanics?.ChoiceSpecs ?? Array.Empty<ChoiceSpec>())
                    {
                        CheckChoiceSpec($"species '{species.Id}'/lineage '{lineage.Id}'/trait '{trait.Id}'", spec);
                    }
                }
            }
        }

        return errors;
    }
}

// <copyright file="CreationPreviewMapper.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;

/// <summary>Maps Core creation previews and protocol requests shared by server creation handlers.</summary>
internal static class CreationPreviewMapper
{
    private static readonly string[] FallbackNames =
    {
        "Alder", "Briar", "Corin", "Dara", "Elowen", "Fenn", "Galen", "Hara",
        "Ilyan", "Jora", "Kael", "Lyra", "Maren", "Nyx", "Orin", "Peri",
        "Quinn", "Rowan", "Sable", "Tarin",
    };

    /// <summary>Maps a Core preview to its protocol DTO.</summary>
    /// <param name="preview">Core preview.</param>
    /// <returns>Protocol preview message.</returns>
    public static CreationPreviewMessage ToMessage(CreationPreview preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        return new CreationPreviewMessage
        {
            Name = preview.Name,
            Alignment = preview.Alignment,
            ClassId = preview.ClassId,
            SpeciesId = preview.SpeciesId,
            LineageId = preview.LineageId,
            BackgroundId = preview.BackgroundId,
            HasAbilityScores = preview.HasAbilityScores,
            AbilityScores = preview.AbilityScores.ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value),
            AbilityModifiers = preview.AbilityModifiers.ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value),
            HitDie = preview.HitDie,
            MaxHp = preview.MaxHp,
            ProficiencyBonus = preview.ProficiencyBonus,
            ArmorClass = preview.ArmorClass,
            Initiative = preview.Initiative,
            PassivePerception = preview.PassivePerception,
            SpellSaveDC = preview.SpellSaveDC,
            SpellAttackBonus = preview.SpellAttackBonus,
            Skills = preview.Skills.Select(skill => new CreationSkillPreviewMessage
            {
                SkillId = skill.SkillId,
                Name = skill.Name,
                Ability = skill.Ability,
                Bonus = skill.Bonus,
                Proficient = skill.Proficient,
                Expertise = skill.Expertise,
            }).ToArray(),
            WeaponAttacks = preview.WeaponAttacks.Select(attack => new CreationWeaponAttackMessage
            {
                ItemId = attack.ItemId,
                WeaponName = attack.WeaponName,
                AttackBonus = attack.AttackBonus,
                DamageSummary = attack.DamageSummary,
                Proficient = attack.Proficient,
                MasteryProperty = attack.MasteryProperty,
            }).ToArray(),
            EquipmentItemIds = preview.EquipmentItemIds.ToArray(),
            CurrencyCopper = preview.CurrencyCopper,
            Languages = preview.Languages.ToArray(),
            FeatureIds = preview.FeatureIds.ToArray(),
            FeatIds = preview.FeatIds.ToArray(),
            TraitIds = preview.TraitIds.ToArray(),
            Cantrips = preview.Cantrips.ToArray(),
            PreparedSpells = preview.PreparedSpells.ToArray(),
            Spellbook = preview.Spellbook.ToArray(),
            WeaponMasteries = preview.WeaponMasteries.ToArray(),
            IsComplete = preview.IsComplete,
        };
    }

    /// <summary>Converts a protocol creation request to a Core creation choice.</summary>
    /// <param name="request">Protocol request.</param>
    /// <returns>Core creation choice.</returns>
    public static CreationChoice ToChoice(CreationChoiceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var kind = (CreationChoiceKind)request.Kind;
        var id = request.Id;
        if (kind == CreationChoiceKind.SetName && string.IsNullOrWhiteSpace(id))
        {
            id = request.CharacterName;
        }

        AbilityScoreMethod? method = request.AbilityScoreMethod is { } methodValue ? (AbilityScoreMethod)methodValue : null;
        IReadOnlyDictionary<Ability, int>? abilities = null;
        if (request.AbilityScores is not null)
        {
            abilities = request.AbilityScores.ToDictionary(pair => Enum.Parse<Ability>(pair.Key, true), pair => pair.Value);
        }

        IReadOnlyDictionary<Ability, int>? increases = null;
        if (request.BackgroundIncreases is not null)
        {
            increases = request.BackgroundIncreases.ToDictionary(pair => Enum.Parse<Ability>(pair.Key, true), pair => pair.Value);
        }

        CreationStep? target = request.TargetStep is { } targetValue ? (CreationStep)targetValue : null;
        return new CreationChoice(
            kind,
            id,
            request.Ids,
            request.SecondaryId,
            method,
            abilities,
            increases,
            request.ClassEquipmentOptionId,
            request.BackgroundEquipmentOptionId,
            request.Cantrips,
            request.PreparedSpells,
            request.Spellbook,
            request.Invocations,
            target);
    }

    /// <summary>Generates distinct content-aware character name suggestions.</summary>
    /// <param name="draft">Creation draft carrying chosen species.</param>
    /// <param name="content">Loaded content for name tables/cultures.</param>
    /// <param name="count">Requested suggestion count.</param>
    /// <param name="seed">Call seed so refreshed suggestions differ.</param>
    /// <returns>Suggested names.</returns>
    public static string[] SuggestNames(CreationState draft, GameContent content, int count, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(content);
        count = Math.Clamp(count, 1, 12);
        var context = new NameGenerationContext(seed, content);
        var names = new List<string>();
        for (var attempt = 0; attempt < count * 4 && names.Count < count; attempt++)
        {
            var fallback = FallbackNames[(attempt + (int)(seed % (ulong)FallbackNames.Length)) % FallbackNames.Length];
            var generated = NameGenerator.GenerateName(
                context,
                new NameGenerationRequest(
                    $"character/{seed}/{attempt}",
                    NameTableCategory.Person,
                    FallbackName: fallback,
                    SpeciesId: draft.SpeciesId));
            generated = generated.Trim();
            if (generated.Length > 0 && !names.Contains(generated, StringComparer.OrdinalIgnoreCase))
            {
                names.Add(generated);
            }
        }

        for (var i = 0; names.Count < count && i < FallbackNames.Length * 2; i++)
        {
            var fallback = FallbackNames[(i + (int)(seed % (ulong)FallbackNames.Length)) % FallbackNames.Length];
            if (!names.Contains(fallback, StringComparer.OrdinalIgnoreCase))
            {
                names.Add(fallback);
            }
        }

        return names.ToArray();
    }
}

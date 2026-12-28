// <copyright file="ClassFeatureRules.Exploration.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using DurationType = Engine.Core.Domain.DurationType;

/// <summary>
/// Exploration and non-combat activation handlers for class/subclass features.
/// </summary>
public static partial class ClassFeatureRules
{
    /// <summary>
    /// Activates a class/subclass feature outside combat, updating the game state.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="actorId">Acting character id.</param>
    /// <param name="activation">Activation payload.</param>
    /// <returns>Updated state and message.</returns>
    public static ClassFeatureUseResult TryActivateExploration(
        GameState state,
        GameContent content,
        Guid actorId,
        ClassFeatureActivation activation)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(activation);
        if (state.ActiveCombat is not null)
        {
            return new ClassFeatureUseResult(state, false, "Feature can only be used in combat.", "Class features with combat actions must be activated during combat.");
        }

        if (!state.Characters.TryGetValue(actorId, out var actor))
        {
            return new ClassFeatureUseResult(state, false, "Unknown character.", "Character not found.");
        }

        if (actor.IsDead || actor.CurrentHp <= 0)
        {
            return new ClassFeatureUseResult(state, false, "Incapacitated.", "Incapacitated characters cannot use class features.");
        }

        var featureId = activation.FeatureId.Trim().ToLowerInvariant();
        if (!RuntimeDefinitions.TryGetValue(featureId, out var definition))
        {
            return new ClassFeatureUseResult(state, false, "Unsupported feature.", $"Feature '{activation.FeatureId}' has no runtime action.");
        }

        if (!HasFeature(actor, content, featureId))
        {
            return new ClassFeatureUseResult(state, false, "Feature not unlocked.", $"{definition.Name} is not unlocked for this character.");
        }

        if (definition.CombatOnly)
        {
            return new ClassFeatureUseResult(state, false, "Combat only.", $"{definition.Name} can only be activated in combat.");
        }

        if (definition.RequiresTarget && activation.TargetId is null && featureId is not "lay-on-hands-1" and not "bardic-inspiration-1" and not "lands-aid" and not "wholeness-of-body")
        {
            return new ClassFeatureUseResult(state, false, "Target required.", $"{definition.Name} requires a target.");
        }

        var targetId = activation.TargetId ?? actorId;
        if (!state.Characters.TryGetValue(targetId, out var target))
        {
            return new ClassFeatureUseResult(state, false, "Unknown target.", "Target character was not found.");
        }

        if (target.IsDead)
        {
            return new ClassFeatureUseResult(state, false, "Invalid target.", "Dead creatures cannot be targeted.");
        }

        var rng = state.Rng;
        Character updatedActor = actor;
        Character? updatedTarget = null;
        string message;
        string? option = activation.OptionId?.Trim().ToLowerInvariant();

        bool Spend(string key, int points, out string? error)
        {
            if (!TrySpendResource(updatedActor, content, key, points, out var spent, out error))
            {
                return false;
            }

            updatedActor = spent;
            return true;
        }

        switch (featureId)
        {
            case "rage-1":
                if (!Spend(RageResource, 1, out var rageError))
                {
                    return Failure(state, rageError);
                }

                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("rage-1", actorId));
                message = $"{actor.Name} enters a Rage.";
                break;

            case "bardic-inspiration-1":
                if (!Spend(BardicInspirationResource, 1, out var inspireError))
                {
                    return Failure(state, inspireError);
                }

                updatedTarget = targetId == actorId ? updatedActor : target;
                updatedTarget = AddEffect(updatedTarget, new ActiveEffect
                {
                    Id = FeatureEffectId("bardic-inspiration-1"),
                    SourceId = actorId.ToString(),
                    Duration = new EffectDuration(DurationType.UntilDispelled),
                    Modifiers = new[] { new ModifierContribution("bardic-inspiration", Bonus: GetBardicInspirationDieSides(actor)) },
                });
                if (targetId == actorId)
                {
                    updatedActor = updatedTarget;
                }

                message = $"{actor.Name} grants Bardic Inspiration to {target.Name} (d{GetBardicInspirationDieSides(actor)}).";
                break;

            case "peerless-skill":
                if (!Spend(BardicInspirationResource, 1, out var peerlessError))
                {
                    return Failure(state, peerlessError);
                }

                updatedActor = AddEffect(updatedActor, new ActiveEffect
                {
                    Id = FeatureEffectId("peerless-skill"),
                    SourceId = actorId.ToString(),
                    Duration = new EffectDuration(DurationType.UntilDispelled),
                    Modifiers = new[] { new ModifierContribution("peerless-skill", Bonus: GetBardicInspirationDieSides(actor)) },
                });
                message = $"{actor.Name} readies Peerless Skill.";
                break;

            case "channel-divinity-2":
                return HandleClericChannelDivinity(state, content, actor, updatedActor, target, activation, option);

            case "divine-intervention-10":
                if (!Spend("divine-intervention-10", 1, out var interventionError))
                {
                    return Failure(state, interventionError);
                }

                if (string.IsNullOrWhiteSpace(activation.SpellId) || !content.Spells.TryGetValue(activation.SpellId, out var interventionSpell))
                {
                    return Failure(state, "Divine Intervention requires a valid Cleric spell id.");
                }

                if (interventionSpell.Level > 5 && !HasFeature(actor, content, "greater-divine-intervention-20"))
                {
                    return Failure(state, "Divine Intervention can invoke Cleric spells of level 5 or lower.");
                }

                var invoked = ApplyInvokedSpellToTarget(content, updatedActor, target, interventionSpell, ref rng);
                updatedTarget = invoked.Target;
                if (targetId == actorId)
                {
                    updatedActor = updatedTarget;
                }

                message = $"{actor.Name} invokes Divine Intervention ({interventionSpell.Name}){invoked.Detail}.";
                break;

            case "preserve-life":
                if (!Spend(ClericChannelDivinityResource, 1, out var preserveError))
                {
                    return Failure(state, preserveError);
                }

                updatedTarget = targetId == actorId ? updatedActor : target;
                var preserveBudget = activation.TargetIds?.Count > 0 ? activation.TargetIds : null;
                var preservePool = 5 * Math.Max(1, GetClassLevel(actor, "cleric"));
                var preserveHeal = Math.Min(preservePool, Math.Max(0, (updatedTarget.MaxHp / 2) - updatedTarget.CurrentHp));
                preserveHeal = activation.Amount is { } requestedPreserve && requestedPreserve > 0 ? Math.Min(preserveHeal, requestedPreserve) : preserveHeal;
                if (preserveHeal <= 0)
                {
                    return Failure(state, $"{target.Name} cannot benefit from Preserve Life right now.");
                }

                updatedTarget = Heal(updatedTarget, preserveHeal);
                if (targetId == actorId)
                {
                    updatedActor = updatedTarget;
                }

                message = $"{actor.Name} uses Preserve Life to restore {preserveHeal} HP to {target.Name}.";
                _ = preserveBudget;
                break;

            case "wild-shape-2":
                if (!Spend(WildShapeResource, 1, out var shapeError))
                {
                    return Failure(state, shapeError);
                }

                var forms = content.Monsters.Values.ToDictionary(m => m.Id, m => m, StringComparer.OrdinalIgnoreCase);
                var requestedForm = !string.IsNullOrWhiteSpace(option)
                    ? option
                    : activation.SpellId ?? activation.ItemId ?? activation.DamageType;
                if (string.IsNullOrWhiteSpace(requestedForm))
                {
                    var availableForms = GetWildShapeFormIds(content);
                    requestedForm = availableForms[0];
                }

                if (!forms.ContainsKey(requestedForm) && !GetWildShapeFormIdsForCatalog().Contains(requestedForm, StringComparer.OrdinalIgnoreCase) && !GetWildShapeFormIds(content).Contains(requestedForm, StringComparer.OrdinalIgnoreCase))
                {
                    return Failure(state, $"Unknown Wild Shape form '{requestedForm}'.");
                }

                updatedActor = RemoveEffectsByPrefix(updatedActor, FeatureEffectId("wild-shape-2"));
                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("wild-shape-2", actorId, variant: requestedForm));
                message = $"{actor.Name} assumes the form of {requestedForm}.";
                break;

            case "wild-companion-2":
                if (!Spend("wild-companion-2", 1, out var companionError))
                {
                    return Failure(state, companionError);
                }

                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("wild-companion-2", actorId));
                message = $"{actor.Name} summons a Fey familiar through Wild Companion.";
                break;

            case "wild-resurgence-5":
                if (option == "wild-shape-to-slot" || activation.SlotLevels is null && option is null)
                {
                    if (option is null && activation.SlotLevels is not null)
                    {
                        option = "slot-to-wild-shape";
                    }
                    else if (option is null)
                    {
                        option = "slot-to-wild-shape";
                    }
                }

                if (option == "slot-to-wild-shape" || option == "wild-shape-to-slot")
                {
                    if (option == "slot-to-wild-shape")
                    {
                        var slotLevel = activation.SlotLevels?.FirstOrDefault() ?? 1;
                        if (!TryConsumeSpellSlot(updatedActor, slotLevel, out var afterSlot, out var slotError))
                        {
                            return Failure(state, slotError);
                        }

                        updatedActor = RestoreResource(afterSlot, content, WildShapeResource, 1);
                        message = $"{actor.Name} converts a level {slotLevel} spell slot into a Wild Shape use.";
                    }
                    else
                    {
                        if (!Spend(WildShapeResource, 1, out var resurgenceError))
                        {
                            return Failure(state, resurgenceError);
                        }

                        updatedActor = RecoverSpellSlots(updatedActor, content, "druid", 1, new[] { 1 }, out _);
                        message = $"{actor.Name} converts a Wild Shape use into a level 1 spell slot.";
                    }
                }
                else
                {
                    return Failure(state, $"Unsupported Wild Resurgence option '{activation.OptionId}'.");
                }

                break;

            case "lands-aid":
                var landsTarget = targetId == actorId ? updatedActor : target;
                var (landsRoll, landsRng) = rng.Roll(DiceExpression.Parse("2d6"));
                rng = landsRng;
                var landsHeal = Math.Max(0, landsRoll.Total + actor.AbilityScores.Modifier(Ability.Wisdom));
                updatedTarget = Heal(landsTarget, landsHeal);
                if (targetId == actorId)
                {
                    updatedActor = updatedTarget;
                }

                message = $"{actor.Name} uses Land's Aid to restore {landsHeal} HP to {target.Name}.";
                break;

            case "natural-recovery":
                if (!Spend("natural-recovery", 1, out var naturalError))
                {
                    return Failure(state, naturalError);
                }

                var naturalBudget = Math.Max(1, (int)Math.Ceiling(GetClassLevel(actor, "druid") / 2.0));
                updatedActor = RecoverSpellSlots(updatedActor, content, "druid", naturalBudget, activation.SlotLevels, out var naturalRecovered);
                message = $"{actor.Name} uses Natural Recovery to recover {naturalRecovered} spell slot level(s).";
                break;

            case "natures-sanctuary":
                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("natures-sanctuary", actorId, durationRounds: 10));
                message = $"{actor.Name} invokes Nature's Sanctuary.";
                break;

            case "second-wind-1":
                if (!Spend("second-wind-1", 1, out var secondWindError))
                {
                    return Failure(state, secondWindError);
                }

                var fighterLevel = Math.Max(1, GetClassLevel(actor, "fighter"));
                var (healRoll, healRng) = rng.Roll(DiceExpression.Parse($"1d10+{fighterLevel}"));
                rng = healRng;
                var healAmount = Math.Max(0, healRoll.Total);
                updatedActor = Heal(updatedActor, healAmount);
                message = $"{actor.Name} uses Second Wind and regains {healAmount} HP.";
                break;

            case "tactical-mind-2":
                if (!Spend("second-wind-1", 1, out var tacticalError))
                {
                    return Failure(state, tacticalError);
                }

                updatedActor = AddEffect(updatedActor, new ActiveEffect
                {
                    Id = FeatureEffectId("tactical-mind-2"),
                    SourceId = actorId.ToString(),
                    Duration = new EffectDuration(DurationType.UntilDispelled),
                    Modifiers = new[] { new ModifierContribution("tactical-mind", Bonus: 10) },
                });
                message = $"{actor.Name} readies Tactical Mind.";
                break;

            case "wholeness-of-body":
                if (!Spend("wholeness-of-body", 1, out var wholenessError))
                {
                    return Failure(state, wholenessError);
                }

                var (wholenessRoll, wholenessRng) = rng.Roll(GetMartialArtsDie(actor));
                rng = wholenessRng;
                var wholenessHeal = Math.Max(1, wholenessRoll.Total + actor.AbilityScores.Modifier(Ability.Wisdom));
                updatedActor = Heal(updatedActor, wholenessHeal);
                message = $"{actor.Name} uses Wholeness of Body and regains {wholenessHeal} HP.";
                break;

            case "lay-on-hands-1":
                var remainingPool = GetRemainingResourceUses(updatedActor, content, "lay-on-hands-1") ?? 0;
                if (remainingPool <= 0)
                {
                    return Failure(state, "Lay On Hands has no healing remaining.");
                }

                var requestedHeal = Math.Clamp(activation.Amount ?? Math.Min(5, remainingPool), 1, remainingPool);
                if (!Spend("lay-on-hands-1", requestedHeal, out var lohError))
                {
                    return Failure(state, lohError);
                }

                var lohTarget = targetId == actorId ? updatedActor : target;
                var actualHeal = Math.Min(requestedHeal, Math.Max(0, lohTarget.MaxHp - lohTarget.CurrentHp));
                updatedTarget = Heal(lohTarget, actualHeal);
                if (HasFeature(actor, content, "restoring-touch-14"))
                {
                    var removable = new[] { "blinded", "charmed", "deafened", "frightened", "paralyzed", "poisoned", "stunned" };
                    var removed = new List<string>();
                    var budget = requestedHeal;
                    foreach (var condition in removable)
                    {
                        if (budget < 5)
                        {
                            break;
                        }

                        var before = updatedTarget.ActiveEffects.Count;
                        updatedTarget = RemoveCondition(updatedTarget, condition);
                        if (updatedTarget.ActiveEffects.Count < before)
                        {
                            removed.Add(condition);
                            budget -= 5;
                        }
                    }

                    if (removed.Count > 0)
                    {
                        message = $"{actor.Name} restores {actualHeal} HP to {target.Name} and removes {string.Join(", ", removed)}.";
                        break;
                    }
                }

                if (targetId == actorId)
                {
                    updatedActor = updatedTarget;
                }

                message = $"{actor.Name} restores {actualHeal} HP to {target.Name} with Lay On Hands.";
                break;

            case "faithful-steed-5":
                if (!Spend("faithful-steed-5", 1, out var steedError))
                {
                    return Failure(state, steedError);
                }

                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("faithful-steed-5", actorId));
                message = $"{actor.Name} summons a faithful steed.";
                break;

            case "favored-enemy-1":
                if (!Spend("favored-enemy-1", 1, out var favoredError))
                {
                    return Failure(state, favoredError);
                }

                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("favored-enemy-1", actorId, variant: targetId.ToString()));
                message = $"{actor.Name} marks {target.Name} as a Favored Enemy (Hunter's Mark).";
                break;

            case "tireless-10":
                if (!Spend("tireless-10", 1, out var tirelessError))
                {
                    return Failure(state, tirelessError);
                }

                var (tirelessRoll, tirelessRng) = rng.Roll(DiceExpression.Parse("1d8"));
                rng = tirelessRng;
                var tempHp = Math.Max(1, tirelessRoll.Total + actor.AbilityScores.Modifier(Ability.Wisdom));
                updatedActor = updatedActor with
                {
                    TemporaryHp = Math.Max(updatedActor.TemporaryHp, tempHp),
                    Exhaustion = Math.Max(0, updatedActor.Exhaustion - 1),
                };
                message = $"{actor.Name} uses Tireless to gain {tempHp} temporary HP.";
                break;

            case "natures-veil-14":
                if (!Spend("natures-veil-14", 1, out var veilError))
                {
                    return Failure(state, veilError);
                }

                updatedActor = AddEffect(updatedActor, new ActiveEffect
                {
                    Id = FeatureEffectId("natures-veil-14"),
                    SourceId = actorId.ToString(),
                    ConditionId = "invisible",
                    Duration = new EffectDuration(DurationType.UntilDispelled),
                });
                message = $"{actor.Name} turns invisible with Nature's Veil.";
                break;

            case "fast-hands":
                return HandleFastHandsExploration(state, content, actor, auth: updatedActor, activation, option);

            case "innate-sorcery-1":
                if (!Spend("innate-sorcery-1", 1, out var innateError))
                {
                    return Failure(state, innateError);
                }

                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("innate-sorcery-1", actorId, durationRounds: 10));
                message = $"{actor.Name} unleashes Innate Sorcery.";
                break;

            case "font-of-magic-2":
                if (option is null or "create-slot")
                {
                    var slotLevel = activation.SlotLevels?.FirstOrDefault() ?? 1;
                    var cost = slotLevel switch { 1 => 2, 2 => 3, 3 => 5, 4 => 6, 5 => 7, _ => -1 };
                    if (cost < 0)
                    {
                        return Failure(state, "Font of Magic can create spell slots of level 1-5.");
                    }

                    if (!TrySpendResource(updatedActor, content, SorceryPointsResource, cost, out var createdChar, out var createError))
                    {
                        return Failure(state, createError);
                    }

                    updatedActor = AddSpellSlot(createdChar, content, "sorcerer", slotLevel, out var created);
                    if (!created)
                    {
                        return Failure(state, $"No expended level {slotLevel} spell slot to create or slot maximum reached.");
                    }

                    message = $"{actor.Name} converts {cost} Sorcery Points into a level {slotLevel} spell slot.";
                }
                else if (option == "convert-slot")
                {
                    var slotLevel = activation.SlotLevels?.FirstOrDefault() ?? 1;
                    if (!TryConsumeSpellSlot(updatedActor, slotLevel, out var afterConvert, out var convertError))
                    {
                        return Failure(state, convertError);
                    }

                    updatedActor = RestoreResource(afterConvert, content, SorceryPointsResource, slotLevel);
                    message = $"{actor.Name} converts a level {slotLevel} spell slot into {slotLevel} Sorcery Points.";
                }
                else
                {
                    return Failure(state, $"Unsupported Font of Magic option '{activation.OptionId}'.");
                }

                break;

            case "sorcery-incarnate-7":
                var remainingInnate = GetRemainingResourceUses(updatedActor, content, "innate-sorcery-1") ?? 0;
                if (remainingInnate > 0)
                {
                    if (!Spend("innate-sorcery-1", 1, out var incarnateError))
                    {
                        return Failure(state, incarnateError);
                    }

                    message = $"{actor.Name} uses Sorcery Incarnate to activate Innate Sorcery.";
                }
                else
                {
                    if (!TrySpendResource(updatedActor, content, SorceryPointsResource, 2, out var incarnateChar, out var spError))
                    {
                        return Failure(state, spError);
                    }

                    updatedActor = incarnateChar;
                    message = $"{actor.Name} spends 2 Sorcery Points to use Sorcery Incarnate.";
                }

                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("innate-sorcery-1", actorId, durationRounds: 10));
                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("sorcery-incarnate-7", actorId, durationRounds: 10));
                break;

            case "dragon-wings":
                if (!Spend("dragon-wings", 1, out var wingsError))
                {
                    return Failure(state, wingsError);
                }

                updatedActor = AddEffect(updatedActor, new ActiveEffect
                {
                    Id = FeatureEffectId("dragon-wings"),
                    SourceId = actorId.ToString(),
                    Duration = new EffectDuration(DurationType.UntilDispelled),
                    Modifiers = new[] { new ModifierContribution("fly-speed", Bonus: 60) },
                });
                message = $"{actor.Name} manifests Dragon Wings and gains a 60-foot flying speed.";
                break;

            case "magical-cunning-2":
                if (!Spend("magical-cunning-2", 1, out var cunningError))
                {
                    return Failure(state, cunningError);
                }

                updatedActor = RecoverPactMagicSlots(updatedActor, content, full: HasFeature(actor, content, "eldritch-master-20"), out var recoveredPact);
                message = recoveredPact > 0
                    ? $"{actor.Name} uses Magical Cunning to recover {recoveredPact} Pact Magic slot(s)."
                    : $"{actor.Name} completes the Magical Cunning rite, but no Pact Magic slots were expended.";
                break;

            case "contact-patron-9":
                if (!Spend("contact-patron-9", 1, out var patronError))
                {
                    return Failure(state, patronError);
                }

                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("contact-patron-9", actorId));
                message = $"{actor.Name} contacts their patron with Contact Patron.";
                break;

            case "arcane-recovery-1":
                if (!Spend("arcane-recovery-1", 1, out var arcaneError))
                {
                    return Failure(state, arcaneError);
                }

                var arcaneBudget = Math.Max(1, (int)Math.Ceiling(GetClassLevel(actor, "wizard") / 2.0));
                updatedActor = RecoverSpellSlots(updatedActor, content, "wizard", arcaneBudget, activation.SlotLevels, out var arcaneRecovered);
                message = $"{actor.Name} uses Arcane Recovery to recover {arcaneRecovered} spell slot level(s).";
                break;

            case "memorize-spell-5":
                if (string.IsNullOrWhiteSpace(activation.SpellId) || string.IsNullOrWhiteSpace(activation.OptionId))
                {
                    return Failure(state, "Memorize Spell requires OptionId (old prepared spell) and SpellId (new spell from spellbook).");
                }

                var oldSpell = activation.OptionId.Trim().ToLowerInvariant();
                var newSpell = activation.SpellId.Trim().ToLowerInvariant();
                var spellbook = SpellRules.GetEffectiveSpellbook(actor, content);
                if (!spellbook.Contains(newSpell) || !content.Spells.ContainsKey(newSpell))
                {
                    return Failure(state, $"'{newSpell}' is not in the Wizard spellbook.");
                }

                var prepared = updatedActor.Spellcasting.PreparedSpells.ToList();
                var oldIndex = prepared.FindIndex(id => string.Equals(id, oldSpell, StringComparison.OrdinalIgnoreCase));
                if (oldIndex < 0)
                {
                    return Failure(state, $"'{oldSpell}' is not a prepared Wizard spell.");
                }

                prepared[oldIndex] = newSpell;
                updatedActor = updatedActor with
                {
                    Spellcasting = updatedActor.Spellcasting with { PreparedSpells = prepared.ToArray() },
                };
                message = $"{actor.Name} replaces prepared spell {oldSpell} with {newSpell}.";
                break;

            case "stroke-of-luck-20":
                if (!Spend("stroke-of-luck-20", 1, out var luckError))
                {
                    return Failure(state, luckError);
                }

                updatedActor = AddEffect(updatedActor, CreateFeatureEffect("stroke-of-luck-20", actorId));
                message = $"{actor.Name} readies Stroke of Luck.";
                break;

            case "martial-arts-1":
                return Failure(state, "Martial Arts can only be used in combat.");

            default:
                return new ClassFeatureUseResult(state, false, "Unsupported feature.", $"{definition.Name} cannot be activated outside combat.");
        }

        var characters = new Dictionary<Guid, Character>(state.Characters)
        {
            [actorId] = updatedActor,
        };
        if (updatedTarget is not null && targetId != actorId)
        {
            characters[targetId] = updatedTarget;
        }

        return new ClassFeatureUseResult(state with { Characters = characters, Rng = rng }, true, message);
    }

    private static ClassFeatureUseResult Failure(GameState state, string? error)
        => new(state, false, error ?? "Feature activation failed.", error ?? "Feature activation failed.");

    private static ClassFeatureUseResult HandleClericChannelDivinity(
        GameState state,
        GameContent content,
        Character originalActor,
        Character updatedActor,
        Character target,
        ClassFeatureActivation activation,
        string? option)
    {
        var chosenOption = option ?? "divine-spark";
        if (chosenOption == "turn-undead")
        {
            return Failure(state, "Turn Undead can only be used in combat.");
        }

        if (chosenOption != "divine-spark")
        {
            return Failure(state, $"Unsupported Channel Divinity option '{activation.OptionId}'.");
        }

        if (!TrySpendResource(updatedActor, content, ClericChannelDivinityResource, 1, out var spent, out var error))
        {
            return Failure(state, error);
        }

        updatedActor = spent;
        var clericLevel = Math.Max(1, GetClassLevel(originalActor, "cleric"));
        var dice = clericLevel >= 17 ? 4 : clericLevel >= 11 ? 3 : clericLevel >= 5 ? 2 : 1;
        var (roll, rng) = state.Rng.Roll(DiceExpression.Parse($"{dice}d8"));
        var heal = Math.Max(1, roll.Total + originalActor.AbilityScores.Modifier(Ability.Wisdom));
        var updatedTarget = target.Id == originalActor.Id ? Heal(updatedActor, heal) : Heal(target, heal);
        if (target.Id == originalActor.Id)
        {
            updatedActor = updatedTarget;
        }

        var characters = new Dictionary<Guid, Character>(state.Characters)
        {
            [originalActor.Id] = updatedActor,
        };
        if (target.Id != originalActor.Id)
        {
            characters[target.Id] = updatedTarget;
        }

        return new ClassFeatureUseResult(
            state with { Characters = characters, Rng = rng },
            true,
            $"{originalActor.Name} uses Divine Spark to restore {heal} HP to {target.Name}.");
    }

    private static ClassFeatureUseResult HandleFastHandsExploration(
        GameState state,
        GameContent content,
        Character actor,
        Character auth,
        ClassFeatureActivation activation,
        string? option)
    {
        var chosen = option ?? "pickpocket";
        if (chosen == "pickpocket")
        {
            return new ClassFeatureUseResult(state, false, "Use the Pickpocket action.", "Fast Hands allows pickpocketing as a Bonus Action in combat or through the Pickpocket exploration flow.");
        }

        if (chosen == "disarm-trap")
        {
            if (string.IsNullOrWhiteSpace(activation.ObjectId))
            {
                return new ClassFeatureUseResult(state, false, "Trap required.", "Fast Hands disarm-trap requires a trap id.");
            }

            var result = ExplorationRules.DisarmTrap(state, content, actor.Id, activation.ObjectId);
            return new ClassFeatureUseResult(result.State, result.Success, result.Success ? "Disarmed trap with Fast Hands." : result.Error ?? "Disarm failed.", result.Error);
        }

        if (chosen == "pick-lock")
        {
            if (state.Exploration is null || string.IsNullOrWhiteSpace(activation.ObjectId) || !state.Exploration.Doors.TryGetValue(activation.ObjectId, out var doorState))
            {
                return new ClassFeatureUseResult(state, false, "Door required.", "Fast Hands pick-lock requires a door id.");
            }

            if (doorState.Unlocked)
            {
                return new ClassFeatureUseResult(state, false, "Already unlocked.", "The door is already unlocked.");
            }

            if (!InventoryRules.GetCarriedToolProficiencyIds(actor.Inventory, content.Items).Contains("thieves-tools"))
            {
                return new ClassFeatureUseResult(state, false, "Tools required.", "You need Thieves' Tools to pick this lock.");
            }

            var context = CreateCheckContext(actor, content);
            var modifiers = CharacterEffectRules.GetCheckModifiers(actor, content, null, Ability.Dexterity);
            var dc = content.Scenes.TryGetValue(state.Exploration.SceneId ?? string.Empty, out var scene)
                ? scene.Doors.FirstOrDefault(d => string.Equals(d.Id, activation.ObjectId, StringComparison.OrdinalIgnoreCase))?.UnlockDC ?? 12
                : 12;
            var check = SkillRules.RollToolCheck(context, Ability.Dexterity, "thieves-tools", dc, modifiers, state.Rng);
            var updatedState = state with { Rng = check.NextRngState };
            if (!check.Success)
            {
                return new ClassFeatureUseResult(updatedState, false, $"Lockpick failed ({check.Total} vs DC {dc}).", "Lockpick failed.");
            }

            return new ClassFeatureUseResult(
                updatedState with
                {
                    Exploration = updatedState.Exploration! with
                    {
                        Doors = new Dictionary<string, DoorRuntimeState>(updatedState.Exploration.Doors, StringComparer.OrdinalIgnoreCase)
                        {
                            [activation.ObjectId] = doorState with { Unlocked = true },
                        },
                    },
                },
                true,
                $"Picked the lock as a Bonus Action ({check.Total} vs DC {dc}).");
        }

        return new ClassFeatureUseResult(state, true, $"{actor.Name} uses Fast Hands to {chosen}.");
    }

    private static (Character Target, string Detail) ApplyInvokedSpellToTarget(
        GameContent content,
        Character actor,
        Character target,
        SpellDefinition spell,
        ref RngState rng)
    {
        var effects = SpellRules.GetScaledEffects(spell, spell.Level, actor.Level);
        var parts = new List<string>();
        foreach (var effect in effects)
        {
            if (effect.Kind == "healing" && effect.Dice is { } healDice)
            {
                var (roll, next) = rng.Roll(healDice);
                rng = next;
                var amount = Math.Max(0, roll.Total);
                target = Heal(target, amount);
                parts.Add($"healed {amount}");
            }
            else if (effect.Kind == "condition" && !string.IsNullOrWhiteSpace(effect.ConditionId) && content.Conditions.ContainsKey(effect.ConditionId))
            {
                target = AddEffect(target, new ActiveEffect
                {
                    Id = $"invoked:{spell.Id}:{effect.ConditionId}",
                    SourceId = actor.Id.ToString(),
                    ConditionId = effect.ConditionId,
                    Duration = new EffectDuration(DurationType.Rounds, 10, DurationBoundary.RoundTick),
                });
                parts.Add(effect.ConditionId);
            }
        }

        var detail = parts.Count > 0 ? $" ({string.Join(", ", parts)})" : string.Empty;
        return (target, detail);
    }

    private static Character Heal(Character character, int amount)
    {
        if (amount <= 0 || character.IsDead)
        {
            return character;
        }

        return character with { CurrentHp = Math.Min(character.MaxHp, character.CurrentHp + amount) };
    }

    private static Character AddEffect(Character character, ActiveEffect effect)
        => character with { ActiveEffects = ActiveEffectRules.Apply(character.ActiveEffects, effect) };

    private static Character RemoveEffectsByPrefix(Character character, string prefix)
        => character with
        {
            ActiveEffects = character.ActiveEffects
                .Where(effect => !effect.Id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .ToArray(),
        };

    private static Character RemoveCondition(Character character, string conditionId)
        => character with
        {
            ActiveEffects = character.ActiveEffects
                .Where(effect => !string.Equals(effect.ConditionId, conditionId, StringComparison.OrdinalIgnoreCase))
                .ToArray(),
        };

    private static bool TryConsumeSpellSlot(Character character, int level, out Character updated, out string? error)
    {
        updated = character;
        error = null;
        if (level <= 0 || !character.Spellcasting.SlotsRemaining.TryGetValue(level, out var remaining) || remaining <= 0)
        {
            error = $"No level {level} spell slot remaining.";
            return false;
        }

        var slots = new Dictionary<int, int>(character.Spellcasting.SlotsRemaining);
        if (remaining <= 1)
        {
            slots.Remove(level);
        }
        else
        {
            slots[level] = remaining - 1;
        }

        updated = character with { Spellcasting = character.Spellcasting with { SlotsRemaining = slots } };
        return true;
    }

    private static Character AddSpellSlot(Character character, GameContent content, string classId, int level, out bool added)
    {
        added = false;
        var max = ProgressionRules.GetClassSpellSlots(character, content, classId);
        if (!max.TryGetValue(level, out var maxCount))
        {
            return character;
        }

        var slots = new Dictionary<int, int>(character.Spellcasting.SlotsRemaining);
        slots.TryGetValue(level, out var current);
        if (current >= maxCount)
        {
            return character;
        }

        slots[level] = current + 1;
        added = true;
        return character with { Spellcasting = character.Spellcasting with { SlotsRemaining = slots } };
    }

    private static Character RecoverSpellSlots(
        Character character,
        GameContent content,
        string classId,
        int budget,
        IReadOnlyList<int>? requestedLevels,
        out int recoveredLevels)
    {
        recoveredLevels = 0;
        var max = ProgressionRules.GetClassSpellSlots(character, content, classId);
        if (max.Count == 0)
        {
            return character;
        }

        var slots = new Dictionary<int, int>(character.Spellcasting.SlotsRemaining);
        var remainingBudget = budget;
        var levels = requestedLevels is { Count: > 0 }
            ? requestedLevels.Distinct().OrderByDescending(level => level)
            : max.Keys.OrderByDescending(level => level);
        foreach (var level in levels)
        {
            if (level <= 0 || !max.TryGetValue(level, out var maxCount) || remainingBudget < level)
            {
                continue;
            }

            slots.TryGetValue(level, out var current);
            if (current >= maxCount)
            {
                continue;
            }

            var canAdd = Math.Min(maxCount - current, remainingBudget / level);
            if (canAdd <= 0)
            {
                continue;
            }

            slots[level] = current + canAdd;
            remainingBudget -= canAdd * level;
            recoveredLevels += canAdd * level;
        }

        return recoveredLevels == 0
            ? character
            : character with { Spellcasting = character.Spellcasting with { SlotsRemaining = slots } };
    }

    private static Character RecoverPactMagicSlots(Character character, GameContent content, bool full, out int recovered)
    {
        recovered = 0;
        var maxSlots = ProgressionRules.GetClassSpellSlots(character, content, "warlock");
        if (maxSlots.Count == 0)
        {
            return character;
        }

        var slots = new Dictionary<int, int>(character.Spellcasting.SlotsRemaining);
        foreach (var (level, maxCount) in maxSlots)
        {
            slots.TryGetValue(level, out var current);
            var missing = Math.Max(0, maxCount - current);
            if (missing <= 0)
            {
                continue;
            }

            var amount = full || character.Level >= 20 ? missing : Math.Max(1, (int)Math.Ceiling(missing / 2.0));
            amount = Math.Min(missing, amount);
            slots[level] = current + amount;
            recovered += amount;
        }

        return recovered == 0
            ? character
            : character with { Spellcasting = character.Spellcasting with { SlotsRemaining = slots } };
    }
}

// <copyright file="CombatRules.Features.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using DurationType = Engine.Core.Domain.DurationType;

/// <summary>
/// Combat activation and trigger resolution for class and subclass features.
/// </summary>
public static partial class CombatRules
{
    private static readonly string[] CunningStrikeRiders =
    {
        "cunning-poison",
        "cunning-trip",
        "cunning-withdraw",
        "cunning-daze",
        "cunning-knockout",
        "cunning-obscure",
        "cunning-stealth-attack",
    };

    private static CombatResult ResolveUseFeature(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng)
    {
        if (actor.Character is null || string.IsNullOrWhiteSpace(action.FeatureId))
        {
            return Fail(state, rng, "Class feature activation requires a player character and feature id.");
        }

        var content = context.Content;
        var featureId = action.FeatureId.Trim().ToLowerInvariant();
        if (!ClassFeatureRules.HasFeature(actor.Character, content, featureId))
        {
            return Fail(state, rng, $"Feature '{action.FeatureId}' is not unlocked for this character.");
        }

        if (!ClassFeatureRules.TryGetRuntimeDefinition(featureId, out var definition))
        {
            return Fail(state, rng, $"Feature '{featureId}' is not directly activatable.");
        }

        if (!state.Allowances.TryGetValue(actor.Id, out var allowances))
        {
            return Fail(state, rng, "No action allowances available.");
        }

        var activation = definition.Activation;
        switch (activation)
        {
            case "bonus-action":
                if (allowances.BonusActions < 1)
                {
                    return Fail(state, rng, "No Bonus Action remaining.");
                }

                allowances = allowances with { BonusActions = allowances.BonusActions - 1 };
                break;
            case "action":
                if (allowances.Actions < 1)
                {
                    return Fail(state, rng, "No Action remaining.");
                }

                allowances = allowances with { Actions = allowances.Actions - 1 };
                break;
            case "reaction":
                if (allowances.Reactions < 1)
                {
                    return Fail(state, rng, "No Reaction remaining.");
                }

                allowances = allowances with { Reactions = allowances.Reactions - 1 };
                break;
            case "free":
            case "on-cast":
                break;
            default:
                return Fail(state, rng, $"Feature '{featureId}' cannot be directly activated.");
        }

        state = WithAllowances(state, actor.Id, allowances);
        var events = new List<CombatEvent>();
        var option = action.FeatureOptionId?.Trim().ToLowerInvariant();
        string? failure = null;

        CombatantState CurrentActor() => state.Combatants[actor.Id];

        void UpdateActor(CombatantState updated)
        {
            state = ReplaceCombatant(state, updated);
        }

        bool Spend(string resourceKey, int points)
        {
            var current = CurrentActor();
            if (current.Character is null)
            {
                failure = "Missing character state.";
                return false;
            }

            if (!ClassFeatureRules.TrySpendResource(current.Character, content, resourceKey, points, out var updated, out var error))
            {
                failure = error ?? "Feature resource unavailable.";
                return false;
            }

            UpdateActor(current with { Character = updated });
            return true;
        }

        void AddEffect(ActiveEffect effect, Guid? targetId = null)
        {
            var target = targetId is { } id ? state.Combatants[id] : CurrentActor();
            var updated = target with { ActiveEffects = ActiveEffectRules.Apply(target.ActiveEffects, effect) };
            if (target.Id == actor.Id)
            {
                updated = updated with
                {
                    Character = target.Character is null ? null : target.Character with { ActiveEffects = updated.ActiveEffects },
                };
            }

            state = ReplaceCombatant(state, updated);
        }

        bool HealSelf(int amount)
        {
            var current = CurrentActor();
            var healed = HealCombatant(current, amount);
            UpdateActor(healed);
            events.Add(new CombatEvent("healed", current.Id, current.Id, Math.Max(0, healed.Hp - current.Hp), featureId));
            return true;
        }

        bool HealTarget(Guid targetId, int amount)
        {
            if (!state.Combatants.TryGetValue(targetId, out var target))
            {
                failure = "Target not found.";
                return false;
            }

            var healed = HealCombatant(target, amount);
            UpdateActor(healed);
            events.Add(new CombatEvent("healed", healed.Id, healed.Id, Math.Max(0, healed.Hp - target.Hp), featureId));
            return true;
        }

        void ApplyConditionToCombatant(Guid targetId, string conditionId, int rounds)
        {
            if (state.Combatants.TryGetValue(targetId, out var target))
            {
                state = ReplaceCombatant(state, ApplyCondition(target, conditionId, actor.Id, rounds, content));
            }
        }

        void RemoveConditionFromCombatant(Guid targetId, string conditionId)
        {
            if (state.Combatants.TryGetValue(targetId, out var target))
            {
                state = ReplaceCombatant(state, RemoveCondition(target, conditionId));
            }
        }

        void RemoveEffectFromCombatant(Guid targetId, string effectId)
        {
            if (state.Combatants.TryGetValue(targetId, out var target))
            {
                var updated = target with
                {
                    ActiveEffects = target.ActiveEffects
                        .Where(effect => !string.Equals(effect.Id, effectId, StringComparison.OrdinalIgnoreCase))
                        .ToArray(),
                };
                if (updated.Character is not null)
                {
                    updated = updated with { Character = updated.Character with { ActiveEffects = updated.ActiveEffects } };
                }

                state = ReplaceCombatant(state, updated);
            }
        }

        bool TryGetTarget(bool hostile, out Guid targetId, out CombatantState target, int maxRangeFeet = 60)
        {
            target = null!;
            if (action.TargetId is not { } requested || !state.Combatants.TryGetValue(requested, out var found))
            {
                failure = "A valid target is required.";
                targetId = Guid.Empty;
                return false;
            }

            if (found.IsDead || found.Hp <= 0)
            {
                failure = "Target is already defeated.";
                targetId = Guid.Empty;
                return false;
            }

            var sameTeam = string.Equals(found.Team, actor.Team, StringComparison.OrdinalIgnoreCase);
            if (hostile && sameTeam)
            {
                failure = "Target must be hostile.";
                targetId = Guid.Empty;
                return false;
            }

            if (!hostile && !sameTeam)
            {
                failure = "Target must be an ally.";
                targetId = Guid.Empty;
                return false;
            }

            if (GridDistanceFeet(actor.Position, found.Position) > maxRangeFeet)
            {
                failure = $"Target is out of range ({maxRangeFeet} ft).";
                targetId = Guid.Empty;
                return false;
            }

            targetId = found.Id;
            target = found;
            return true;
        }

        bool PerformUnarmedStrike(Guid targetId, bool applyOpenHand = false)
        {
            var current = CurrentActor();
            if (current.Character is null)
            {
                failure = "Missing character state.";
                return false;
            }

            var dex = current.AbilityScores.Modifier(Ability.Dexterity);
            var str = current.AbilityScores.Modifier(Ability.Strength);
            var abilityMod = Math.Max(str, dex);
            var pb = ProficiencyBonus.ForLevel(current.Character.Level);
            var sides = ClassFeatureRules.GetMartialArtsDieSides(current.Character);
            var damageType = string.Equals(action.OptionDamageType, "force", StringComparison.OrdinalIgnoreCase) && ClassFeatureRules.HasFeature(current.Character, content, "empowered-strikes-6")
                ? DamageType.Force
                : DamageType.Bludgeoning;
            var strike = new CombatAction(
                CombatActionKind.Attack,
                actor.Id,
                TargetId: targetId,
                AttackBonus: pb + abilityMod,
                DamageDice: new DiceExpression(1, sides, abilityMod),
                DamageType: damageType);
            var result = ResolveAttack(state, current, strike, context, rng, consumeAction: false, freeAttack: true);
            if (!result.Success)
            {
                failure = result.Error ?? "Unarmed strike failed.";
                return false;
            }

            state = result.State;
            rng = result.Rng;
            events.AddRange(result.Events ?? Array.Empty<CombatEvent>());
            var hit = result.Events?.Any(ev => ev.Kind == "attack_roll" && (string.Equals(ev.Message, "hit", StringComparison.OrdinalIgnoreCase) || string.Equals(ev.Message, "critical", StringComparison.OrdinalIgnoreCase))) == true;
            if (applyOpenHand && hit)
            {
                state = ApplyOpenHandTechnique(state, targetId, actor.Id, option, context, ref rng, events);
            }

            return true;
        }

        switch (featureId)
        {
            case "rage-1":
                if (IsWearingHeavyArmor(CurrentActor(), content))
                {
                    return Fail(state, rng, "You cannot enter Rage while wearing Heavy armor.");
                }

                if (!Spend(ClassFeatureRules.RageResource, 1))
                {
                    return Fail(state, rng, failure ?? "No Rage uses remaining.");
                }

                var rager = CurrentActor();
                if (ClassFeatureRules.HasFeature(rager.Character!, content, "mindless-rage"))
                {
                    rager = RemoveCondition(rager, "charmed");
                    rager = RemoveCondition(rager, "frightened");
                }

                rager = rager with
                {
                    ActiveEffects = ActiveEffectRules.Apply(rager.ActiveEffects, CreateCombatFeatureEffect("rage-1", actor.Id, 10)),
                };
                UpdateActor(rager);
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Rage"));
                if (ClassFeatureRules.HasFeature(rager.Character!, content, "instinctive-pounce-7") &&
                    state.Allowances.TryGetValue(actor.Id, out var pounceAllowance))
                {
                    state = WithAllowances(state, actor.Id, pounceAllowance with { MovementFeet = pounceAllowance.MovementFeet + (rager.Speed / 2) });
                    events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Instinctive Pounce"));
                }

                break;

            case "reckless-attack-2":
                AddEffect(CreateCombatFeatureEffect("reckless-attack-2", actor.Id, 2));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Reckless Attack"));
                break;

            case "instinctive-pounce-7":
                if (!ClassFeatureRules.HasFeatureEffect(CurrentActor().ActiveEffects, "rage-1"))
                {
                    return Fail(state, rng, "Instinctive Pounce requires active Rage.");
                }

                if (state.Allowances.TryGetValue(actor.Id, out var pounce))
                {
                    state = WithAllowances(state, actor.Id, pounce with { MovementFeet = pounce.MovementFeet + (CurrentActor().Speed / 2) });
                }

                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Instinctive Pounce"));
                break;

            case "intimidating-presence":
                if (!TryGetTarget(true, out var fearTargetId, out var fearTarget, 30))
                {
                    return Fail(state, rng, failure ?? "Target required.");
                }

                if (!Spend("intimidating-presence", 1))
                {
                    return Fail(state, rng, failure ?? "Intimidating Presence has no uses remaining.");
                }

                if (!actor.Character!.Progression.FeatureResourceUses.ContainsKey("intimidating-presence") &&
                    ClassFeatureRules.GetRemainingResourceUses(actor.Character, content, "intimidating-presence") is null)
                {
                    // Resource tracking is content-driven; missing tracking is allowed for homebrew content.
                }

                var fearDc = ClassFeatureRules.GetFeatureSaveDc(CurrentActor().Character!, Ability.Charisma);
                var fearSave = RollSavingThrow(fearTarget, Ability.Wisdom, fearDc, content, rng);
                rng = fearSave.Rng;
                events.Add(new CombatEvent("saving_throw", fearTargetId, actor.Id, fearSave.Total, fearSave.Success ? "success" : "failure"));
                if (!fearSave.Success)
                {
                    ApplyConditionToCombatant(fearTargetId, "frightened", 10);
                    events.Add(new CombatEvent("condition_applied", actor.Id, fearTargetId, null, "frightened"));
                }

                break;

            case "bardic-inspiration-1":
                if (!Spend(ClassFeatureRules.BardicInspirationResource, 1))
                {
                    return Fail(state, rng, failure ?? "Bardic Inspiration has no uses remaining.");
                }

                var inspirationTarget = action.TargetId is { } inspireTargetId ? inspireTargetId : actor.Id;
                if (!state.Combatants.ContainsKey(inspirationTarget))
                {
                    return Fail(state, rng, "Bardic Inspiration target was not found.");
                }

                var inspireActor = CurrentActor();
                var sides = ClassFeatureRules.GetBardicInspirationDieSides(inspireActor.Character!);
                AddEffect(
                    new ActiveEffect
                    {
                        Id = ClassFeatureRules.FeatureEffectId("bardic-inspiration-1"),
                        SourceId = actor.Id.ToString(),
                        Duration = new EffectDuration(DurationType.UntilDispelled),
                        Modifiers = new[] { new ModifierContribution("bardic-inspiration", Bonus: sides) },
                    },
                    inspirationTarget);
                events.Add(new CombatEvent("feature_activated", actor.Id, inspirationTarget, sides, "Bardic Inspiration"));
                break;

            case "cutting-words":
                if (!TryGetTarget(true, out var cuttingTargetId, out var cuttingTarget, 60))
                {
                    return Fail(state, rng, failure ?? "Target required.");
                }

                if (!Spend(ClassFeatureRules.BardicInspirationResource, 1))
                {
                    return Fail(state, rng, failure ?? "Bardic Inspiration has no uses remaining.");
                }

                var (cutRoll, cutRng) = rng.NextDie(ClassFeatureRules.GetBardicInspirationDieSides(CurrentActor().Character!));
                rng = cutRng;
                AddEffect(
                    new ActiveEffect
                    {
                        Id = ClassFeatureRules.FeatureEffectId("cutting-words", cuttingTargetId.ToString()),
                        SourceId = actor.Id.ToString(),
                        Duration = new EffectDuration(DurationType.Rounds, 1, DurationBoundary.RoundTick),
                        Modifiers = new[] { new ModifierContribution("cutting-words", Bonus: -cutRoll) },
                    },
                    cuttingTargetId);
                events.Add(new CombatEvent("feature_activated", actor.Id, cuttingTargetId, cutRoll, "Cutting Words"));
                _ = cuttingTarget;
                break;

            case "peerless-skill":
                if (!Spend(ClassFeatureRules.BardicInspirationResource, 1))
                {
                    return Fail(state, rng, failure ?? "Bardic Inspiration has no uses remaining.");
                }

                AddEffect(new ActiveEffect
                {
                    Id = ClassFeatureRules.FeatureEffectId("peerless-skill"),
                    SourceId = actor.Id.ToString(),
                    Duration = new EffectDuration(DurationType.Rounds, 1, DurationBoundary.RoundTick),
                    Modifiers = new[] { new ModifierContribution("peerless-skill", Bonus: ClassFeatureRules.GetBardicInspirationDieSides(CurrentActor().Character!)) },
                });
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Peerless Skill"));
                break;

            case "channel-divinity-2":
                if (option == "turn-undead")
                {
                    if (!Spend(ClassFeatureRules.ClericChannelDivinityResource, 1))
                    {
                        return Fail(state, rng, failure ?? "Channel Divinity has no uses remaining.");
                    }

                    var cleric = CurrentActor().Character!;
                    var turnDc = ClassFeatureRules.GetFeatureSaveDc(cleric, Ability.Wisdom);
                    var sear = ClassFeatureRules.HasFeature(cleric, content, "sear-undead-5");
                    foreach (var undead in state.Combatants.Values
                        .Where(c => !c.IsDead && c.Hp > 0 && !string.Equals(c.Team, actor.Team, StringComparison.OrdinalIgnoreCase) && IsUndead(c, content) && GridDistanceFeet(actor.Position, c.Position) <= 30)
                        .OrderBy(c => c.Id)
                        .ToArray())
                    {
                        var save = RollSavingThrow(undead, Ability.Charisma, turnDc, content, rng);
                        rng = save.Rng;
                        events.Add(new CombatEvent("saving_throw", undead.Id, actor.Id, save.Total, save.Success ? "success" : "failure"));
                        if (!save.Success)
                        {
                            ApplyConditionToCombatant(undead.Id, "frightened", 10);
                            ApplyConditionToCombatant(undead.Id, "incapacitated", 10);
                            events.Add(new CombatEvent("condition_applied", actor.Id, undead.Id, null, "frightened"));
                            events.Add(new CombatEvent("condition_applied", actor.Id, undead.Id, null, "incapacitated"));
                            if (sear)
                            {
                                var searDice = Math.Max(1, cleric.AbilityScores.Modifier(Ability.Wisdom));
                                var (searRoll, nextSear) = rng.Roll(new DiceExpression(searDice, 8, 0));
                                rng = nextSear;
                                state = ApplyDamageToState(state, undead.Id, searRoll.Total, DamageType.Radiant, content, out var searTaken, events);
                                events.Add(new CombatEvent("damage", actor.Id, undead.Id, searTaken, "Radiant"));
                            }
                        }
                    }

                    events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Turn Undead"));
                    break;
                }

                if (option == "divine-spark" || string.IsNullOrWhiteSpace(option))
                {
                    if (!Spend(ClassFeatureRules.ClericChannelDivinityResource, 1))
                    {
                        return Fail(state, rng, failure ?? "Channel Divinity has no uses remaining.");
                    }

                    var cleric = CurrentActor().Character!;
                    var diceCount = ClassFeatureRules.GetClassLevel(cleric, "cleric") >= 17 ? 4 : ClassFeatureRules.GetClassLevel(cleric, "cleric") >= 11 ? 3 : ClassFeatureRules.GetClassLevel(cleric, "cleric") >= 5 ? 2 : 1;
                    var (sparkRoll, sparkRng) = rng.Roll(new DiceExpression(diceCount, 8, 0));
                    rng = sparkRng;
                    var sparkAmount = Math.Max(1, sparkRoll.Total + cleric.AbilityScores.Modifier(Ability.Wisdom));
                    var sparkTargetId = action.TargetId ?? actor.Id;
                    if (!state.Combatants.TryGetValue(sparkTargetId, out var sparkTarget))
                    {
                        return Fail(state, rng, "Channel Divinity target was not found.");
                    }

                    if (string.Equals(sparkTarget.Team, actor.Team, StringComparison.OrdinalIgnoreCase))
                    {
                        HealTarget(sparkTargetId, sparkAmount);
                    }
                    else if (IsUndead(sparkTarget, content))
                    {
                        state = ApplyDamageToState(state, sparkTargetId, sparkAmount, DamageType.Radiant, content, out var sparkTaken, events);
                        events.Add(new CombatEvent("damage", actor.Id, sparkTargetId, sparkTaken, "Radiant"));
                    }
                    else
                    {
                        return Fail(state, rng, "Divine Spark heals allies or damages Undead.");
                    }

                    events.Add(new CombatEvent("feature_activated", actor.Id, sparkTargetId, sparkAmount, "Divine Spark"));
                    break;
                }

                return Fail(state, rng, $"Unsupported Channel Divinity option '{action.FeatureOptionId}'.");

            case "preserve-life":
                if (!Spend(ClassFeatureRules.ClericChannelDivinityResource, 1))
                {
                    return Fail(state, rng, failure ?? "Channel Divinity has no uses remaining.");
                }

                var preserveTargetId = action.TargetId ?? actor.Id;
                if (!state.Combatants.TryGetValue(preserveTargetId, out var preserveTarget))
                {
                    return Fail(state, rng, "Preserve Life target was not found.");
                }

                var preservePool = 5 * Math.Max(1, ClassFeatureRules.GetClassLevel(CurrentActor().Character!, "cleric"));
                var preserveAmount = Math.Min(preservePool, Math.Max(0, (preserveTarget.MaxHp / 2) - preserveTarget.Hp));
                preserveAmount = action.FeatureAmount is { } requestedPreserve && requestedPreserve > 0 ? Math.Min(preserveAmount, requestedPreserve) : preserveAmount;
                if (preserveAmount <= 0)
                {
                    return Fail(state, rng, "Preserve Life cannot heal that target further.");
                }

                HealTarget(preserveTargetId, preserveAmount);
                events.Add(new CombatEvent("feature_activated", actor.Id, preserveTargetId, preserveAmount, "Preserve Life"));
                break;

            case "divine-intervention-10":
                return Fail(state, rng, "Divine Intervention requires spell selection outside combat.");

            case "wild-shape-2":
                if (!Spend(ClassFeatureRules.WildShapeResource, 1))
                {
                    return Fail(state, rng, failure ?? "Wild Shape has no uses remaining.");
                }

                var form = option ?? action.SpellId ?? action.ItemId ?? ClassFeatureRules.GetWildShapeFormIds(content).FirstOrDefault() ?? "wolf";
                var shapeActor = CurrentActor();
                var shapeEffect = CreateCombatFeatureEffect("wild-shape-2", actor.Id, 0, form);
                shapeActor = shapeActor with
                {
                    ActiveEffects = ActiveEffectRules.Apply(
                        shapeActor.ActiveEffects.Where(effect => !effect.Id.StartsWith(ClassFeatureRules.FeatureEffectId("wild-shape-2"), StringComparison.OrdinalIgnoreCase)).ToArray(),
                        shapeEffect),
                };
                if (content.Monsters.TryGetValue(form, out var formMonster))
                {
                    shapeActor = shapeActor with { TempHp = Math.Max(shapeActor.TempHp, formMonster.HitPoints) };
                }

                UpdateActor(shapeActor);
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, $"Wild Shape ({form})"));
                break;

            case "wild-resurgence-5":
                var druidActor = CurrentActor();
                if (option is "wild-shape-to-slot")
                {
                    if (!Spend(ClassFeatureRules.WildShapeResource, 1))
                    {
                        return Fail(state, rng, failure ?? "Wild Shape has no uses remaining.");
                    }

                    var restoredChar = TryAddLevelOneSlot(CurrentActor().Character!, content, "druid", out var addedSlot);
                    if (!addedSlot)
                    {
                        return Fail(state, rng, "No level 1 spell slot can be restored.");
                    }

                    UpdateActor(CurrentActor() with { Character = restoredChar });
                }
                else
                {
                    var requestedLevel = action.FeatureSlotLevels?.FirstOrDefault() ?? 1;
                    if (!TryConsumeSlot(CurrentActor().Character!, requestedLevel, out var afterConsume, out var slotError))
                    {
                        return Fail(state, rng, slotError ?? "No spell slot available.");
                    }

                    var restoredChar = ClassFeatureRules.RestoreResource(afterConsume, content, ClassFeatureRules.WildShapeResource, 1);
                    UpdateActor(CurrentActor() with { Character = restoredChar });
                }

                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Wild Resurgence"));
                _ = druidActor;
                break;

            case "wild-companion-2":
            case "natural-recovery":
            case "memorize-spell-5":
            case "arcane-recovery-1":
                return Fail(state, rng, $"{definition.Name} cannot be activated during combat.");

            case "lands-aid":
                var landsTargetId = action.TargetId ?? actor.Id;
                if (!state.Combatants.TryGetValue(landsTargetId, out var landsTarget))
                {
                    return Fail(state, rng, "Land's Aid target was not found.");
                }

                if (string.Equals(landsTarget.Team, actor.Team, StringComparison.OrdinalIgnoreCase))
                {
                    var druidChar = CurrentActor().Character!;
                    var druidLevel = ClassFeatureRules.GetClassLevel(druidChar, "druid");
                    var dice = druidLevel >= 14 ? 4 : druidLevel >= 10 ? 3 : 2;
                    var (landsRoll, landsRng) = rng.Roll(new DiceExpression(dice, 6, 0));
                    rng = landsRng;
                    var landsHeal = Math.Max(0, landsRoll.Total + druidChar.AbilityScores.Modifier(Ability.Wisdom));
                    HealTarget(landsTargetId, landsHeal);
                    events.Add(new CombatEvent("feature_activated", actor.Id, landsTargetId, landsHeal, "Land's Aid"));
                }
                else
                {
                    return Fail(state, rng, "Land's Aid heals allies in combat; hostile targets are handled outside combat.");
                }

                break;

            case "natures-sanctuary":
                AddEffect(CreateCombatFeatureEffect("natures-sanctuary", actor.Id, 10));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Nature's Sanctuary"));
                break;

            case "second-wind-1":
                if (!Spend("second-wind-1", 1))
                {
                    return Fail(state, rng, failure ?? "Second Wind has no uses remaining.");
                }

                var fighterChar = CurrentActor().Character!;
                var fighterLevel = Math.Max(1, ClassFeatureRules.GetClassLevel(fighterChar, "fighter"));
                var (secondRoll, secondRng) = rng.Roll(DiceExpression.Parse($"1d10+{fighterLevel}"));
                rng = secondRng;
                HealSelf(Math.Max(0, secondRoll.Total));
                events.Add(new CombatEvent("feature_activated", actor.Id, actor.Id, secondRoll.Total, "Second Wind"));
                if (ClassFeatureRules.HasFeature(fighterChar, content, "tactical-shift-5") &&
                    state.Allowances.TryGetValue(actor.Id, out var shiftAllowance))
                {
                    state = WithAllowances(state, actor.Id, shiftAllowance with { MovementFeet = shiftAllowance.MovementFeet + (CurrentActor().Speed / 2) });
                    var shifted = CurrentActor() with { IsDisengaged = true };
                    UpdateActor(shifted);
                    events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Tactical Shift"));
                }

                break;

            case "action-surge-one-use-2":
                if (!Spend("action-surge-one-use-2", 1))
                {
                    return Fail(state, rng, failure ?? "Action Surge has no uses remaining.");
                }

                if (state.Allowances.TryGetValue(actor.Id, out var surgeAllowance))
                {
                    state = WithAllowances(state, actor.Id, surgeAllowance with { Actions = surgeAllowance.Actions + 1 });
                }

                events.Add(new CombatEvent("feature_activated", actor.Id, null, 1, "Action Surge"));
                break;

            case "tactical-mind-2":
                if (!Spend("second-wind-1", 1))
                {
                    return Fail(state, rng, failure ?? "Second Wind has no uses remaining.");
                }

                AddEffect(new ActiveEffect
                {
                    Id = ClassFeatureRules.FeatureEffectId("tactical-mind-2"),
                    SourceId = actor.Id.ToString(),
                    Duration = new EffectDuration(DurationType.Rounds, 1, DurationBoundary.RoundTick),
                    Modifiers = new[] { new ModifierContribution("tactical-mind", Bonus: 10) },
                });
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Tactical Mind"));
                break;

            case "tactical-shift-5":
                return Fail(state, rng, "Tactical Shift triggers when you use Second Wind.");

            case "indomitable-one-use-9":
                if (!Spend("indomitable-one-use-9", 1))
                {
                    return Fail(state, rng, failure ?? "Indomitable has no uses remaining.");
                }

                AddEffect(new ActiveEffect
                {
                    Id = ClassFeatureRules.FeatureEffectId("indomitable-one-use-9"),
                    SourceId = actor.Id.ToString(),
                    Duration = new EffectDuration(DurationType.Rounds, 1, DurationBoundary.RoundTick),
                    Modifiers = new[] { new ModifierContribution("indomitable", Bonus: Math.Max(1, ClassFeatureRules.GetClassLevel(CurrentActor().Character!, "fighter"))) },
                });
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Indomitable"));
                break;

            case "martial-arts-1":
                if (!TryGetTarget(true, out var martialTargetId, out _, 5))
                {
                    return Fail(state, rng, failure ?? "Target required.");
                }

                if (!PerformUnarmedStrike(martialTargetId))
                {
                    return Fail(state, rng, failure ?? "Martial Arts attack failed.");
                }

                events.Add(new CombatEvent("feature_activated", actor.Id, martialTargetId, null, "Martial Arts"));
                break;

            case "monks-focus-2":
                if (option is null or "flurry-of-blows")
                {
                    if (!TryGetTarget(true, out var flurryTargetId, out _, 5))
                    {
                        return Fail(state, rng, failure ?? "Flurry of Blows requires a target within reach.");
                    }

                    if (!Spend(ClassFeatureRules.FocusResource, 1))
                    {
                        return Fail(state, rng, failure ?? "No Focus Points remaining.");
                    }

                    var hasOpenHand = ClassFeatureRules.HasFeature(CurrentActor().Character!, content, "open-hand-technique");
                    if (!PerformUnarmedStrike(flurryTargetId, applyOpenHand: hasOpenHand))
                    {
                        return Fail(state, rng, failure ?? "Flurry of Blows failed.");
                    }

                    if (state.Combatants.TryGetValue(flurryTargetId, out var secondFlurryTarget) && !secondFlurryTarget.IsDead && secondFlurryTarget.Hp > 0)
                    {
                        PerformUnarmedStrike(flurryTargetId, applyOpenHand: hasOpenHand);
                    }

                    events.Add(new CombatEvent("feature_activated", actor.Id, flurryTargetId, null, "Flurry of Blows"));
                }
                else if (option == "patient-defense")
                {
                    if (!Spend(ClassFeatureRules.FocusResource, 1))
                    {
                        return Fail(state, rng, failure ?? "No Focus Points remaining.");
                    }

                    var monk = CurrentActor() with { IsDodging = true, IsDisengaged = true };
                    if (ClassFeatureRules.HasFeature(monk.Character!, content, "heightened-focus-10"))
                    {
                        var (focusRoll, focusRng) = rng.Roll(new DiceExpression(2, ClassFeatureRules.GetMartialArtsDieSides(monk.Character!), 0));
                        rng = focusRng;
                        monk = monk with { TempHp = Math.Max(monk.TempHp, focusRoll.Total + monk.AbilityScores.Modifier(Ability.Wisdom)) };
                    }

                    UpdateActor(monk);
                    events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Patient Defense"));
                }
                else if (option == "step-of-the-wind")
                {
                    var spentFocus = Spend(ClassFeatureRules.FocusResource, 1);
                    var allowance = state.Allowances[actor.Id];
                    var updatedAllowance = allowance with
                    {
                        MovementFeet = allowance.MovementFeet + CurrentActor().Speed * (spentFocus ? 2 : 1),
                    };
                    state = WithAllowances(state, actor.Id, updatedAllowance);
                    if (spentFocus)
                    {
                        UpdateActor(CurrentActor() with { IsDisengaged = true });
                    }

                    events.Add(new CombatEvent("feature_activated", actor.Id, null, allowance.MovementFeet, "Step of the Wind"));
                }
                else
                {
                    return Fail(state, rng, $"Unsupported Monk's Focus option '{action.FeatureOptionId}'.");
                }

                break;

            case "uncanny-metabolism-2":
                if (!Spend("uncanny-metabolism-2", 1))
                {
                    return Fail(state, rng, failure ?? "Uncanny Metabolism has no uses remaining.");
                }

                var monkChar = CurrentActor().Character!;
                var focusState = ProgressionRules.GetFeatureResourceStates(monkChar, content)
                    .FirstOrDefault(resource => string.Equals(resource.FeatureId, ClassFeatureRules.FocusResource, StringComparison.OrdinalIgnoreCase));
                if (focusState is not null)
                {
                    var uses = new Dictionary<string, int>(monkChar.Progression.FeatureResourceUses, StringComparer.OrdinalIgnoreCase)
                    {
                        [focusState.FeatureId] = 0,
                    };
                    monkChar = monkChar with { Progression = monkChar.Progression with { FeatureResourceUses = uses } };
                    UpdateActor(CurrentActor() with { Character = monkChar });
                }

                var (metabolismRoll, metabolismRng) = rng.Roll(new DiceExpression(1, ClassFeatureRules.GetMartialArtsDieSides(monkChar), Math.Max(1, ClassFeatureRules.GetClassLevel(monkChar, "monk"))));
                rng = metabolismRng;
                HealSelf(Math.Max(0, metabolismRoll.Total));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Uncanny Metabolism"));
                break;

            case "deflect-attacks-3":
                AddEffect(CreateCombatFeatureEffect("deflect-attacks-3", actor.Id, 2));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Deflect Attacks"));
                break;

            case "wholeness-of-body":
                if (!Spend("wholeness-of-body", 1))
                {
                    return Fail(state, rng, failure ?? "Wholeness of Body has no uses remaining.");
                }

                var wholenessChar = CurrentActor().Character!;
                var (wholenessRoll, wholenessRng) = rng.Roll(ClassFeatureRules.GetMartialArtsDie(wholenessChar));
                rng = wholenessRng;
                HealSelf(Math.Max(1, wholenessRoll.Total + wholenessChar.AbilityScores.Modifier(Ability.Wisdom)));
                events.Add(new CombatEvent("feature_activated", actor.Id, actor.Id, wholenessRoll.Total, "Wholeness of Body"));
                break;

            case "quivering-palm":
                if (!TryGetTarget(true, out var palmTargetId, out var palmTarget, 5))
                {
                    return Fail(state, rng, failure ?? "Quivering Palm requires a target within reach.");
                }

                if (palmTarget.ActiveEffects.Any(effect => string.Equals(effect.Id, ClassFeatureRules.FeatureEffectId("quivering-palm"), StringComparison.OrdinalIgnoreCase) && string.Equals(effect.SourceId, actor.Id.ToString(), StringComparison.OrdinalIgnoreCase)))
                {
                    var palmActor = CurrentActor();
                    RemoveEffectFromCombatant(palmTargetId, ClassFeatureRules.FeatureEffectId("quivering-palm"));
                    var palmDc = ClassFeatureRules.GetFeatureSaveDc(palmActor.Character!, Ability.Wisdom);
                    var save = RollSavingThrow(palmTarget, Ability.Constitution, palmDc, content, rng);
                    rng = save.Rng;
                    var (palmRoll, palmRng) = rng.Roll(new DiceExpression(10, 12, 0));
                    rng = palmRng;
                    var amount = save.Success ? palmRoll.Total / 2 : palmRoll.Total;
                    state = ApplyDamageToState(state, palmTargetId, amount, DamageType.Force, content, out var palmTaken, events);
                    events.Add(new CombatEvent("saving_throw", palmTargetId, actor.Id, save.Total, save.Success ? "success" : "failure"));
                    events.Add(new CombatEvent("damage", actor.Id, palmTargetId, palmTaken, "Force"));
                    events.Add(new CombatEvent("feature_activated", actor.Id, palmTargetId, palmTaken, "Quivering Palm"));
                }
                else
                {
                    return Fail(state, rng, "Quivering Palm must be applied with an Unarmed Strike hit before it can be ended.");
                }

                break;

            case "lay-on-hands-1":
                var layTargetId = action.TargetId ?? actor.Id;
                if (!state.Combatants.TryGetValue(layTargetId, out var layTarget))
                {
                    return Fail(state, rng, "Lay On Hands target was not found.");
                }

                var layRemaining = ClassFeatureRules.GetRemainingResourceUses(CurrentActor().Character!, content, "lay-on-hands-1") ?? 0;
                if (layRemaining <= 0)
                {
                    return Fail(state, rng, "Lay On Hands has no healing remaining.");
                }

                var layRequested = Math.Clamp(action.FeatureAmount ?? Math.Min(5, layRemaining), 1, layRemaining);
                if (!Spend("lay-on-hands-1", layRequested))
                {
                    return Fail(state, rng, failure ?? "Lay On Hands failed.");
                }

                var layActual = Math.Min(layRequested, Math.Max(0, layTarget.MaxHp - layTarget.Hp));
                HealTarget(layTargetId, layActual);
                if (ClassFeatureRules.HasFeature(CurrentActor().Character!, content, "restoring-touch-14"))
                {
                    var budget = layRequested;
                    foreach (var condition in new[] { "blinded", "charmed", "deafened", "frightened", "paralyzed", "poisoned", "stunned" })
                    {
                        if (budget < 5)
                        {
                            break;
                        }

                        if (state.Combatants.TryGetValue(layTargetId, out var conditionTarget) &&
                            conditionTarget.ActiveEffects.Any(effect => string.Equals(effect.ConditionId, condition, StringComparison.OrdinalIgnoreCase)))
                        {
                            RemoveConditionFromCombatant(layTargetId, condition);
                            budget -= 5;
                            events.Add(new CombatEvent("feature_activated", actor.Id, layTargetId, null, $"Restoring Touch ({condition})"));
                        }
                    }
                }

                events.Add(new CombatEvent("feature_activated", actor.Id, layTargetId, layActual, "Lay On Hands"));
                break;

            case "channel-divinity-3":
                if (!Spend(ClassFeatureRules.PaladinChannelDivinityResource, 1))
                {
                    return Fail(state, rng, failure ?? "Channel Divinity has no uses remaining.");
                }

                if (option == "abjure-foes" || option == "divine-sense")
                {
                    events.Add(new CombatEvent("feature_activated", actor.Id, action.TargetId, null, option == "abjure-foes" ? "Abjure Foes" : "Divine Sense"));
                    if (option == "abjure-foes" && action.TargetIds is { Count: > 0 })
                    {
                        foreach (var abjureId in action.TargetIds)
                        {
                            ApplyPaladinAbjure(state.Combatants.GetValueOrDefault(abjureId), ref state, actor, content, ref rng, events);
                        }
                    }

                    break;
                }

                return Fail(state, rng, $"Unsupported Paladin Channel Divinity option '{action.FeatureOptionId}'.");

            case "abjure-foes-9":
                if (!Spend(ClassFeatureRules.PaladinChannelDivinityResource, 1))
                {
                    return Fail(state, rng, failure ?? "Channel Divinity has no uses remaining.");
                }

                if (!TryGetTarget(true, out var abjureTargetId, out var abjureTarget, 30))
                {
                    return Fail(state, rng, failure ?? "Abjure Foes requires a target within 30 feet.");
                }

                ApplyPaladinAbjure(abjureTarget, ref state, actor, content, ref rng, events);
                events.Add(new CombatEvent("feature_activated", actor.Id, abjureTargetId, null, "Abjure Foes"));
                break;

            case "faithful-steed-5":
                if (!Spend("faithful-steed-5", 1))
                {
                    return Fail(state, rng, failure ?? "Faithful Steed has no uses remaining.");
                }

                AddEffect(CreateCombatFeatureEffect("faithful-steed-5", actor.Id));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Faithful Steed"));
                break;

            case "sacred-weapon":
                if (!Spend(ClassFeatureRules.PaladinChannelDivinityResource, 1))
                {
                    return Fail(state, rng, failure ?? "Channel Divinity has no uses remaining.");
                }

                AddEffect(CreateCombatFeatureEffect("sacred-weapon", actor.Id, 10));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Sacred Weapon"));
                break;

            case "holy-nimbus":
                if (!Spend("holy-nimbus", 1))
                {
                    return Fail(state, rng, failure ?? "Holy Nimbus has no uses remaining.");
                }

                AddEffect(CreateCombatFeatureEffect("holy-nimbus", actor.Id, 10));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Holy Nimbus"));
                break;

            case "favored-enemy-1":
                if (!TryGetTarget(true, out var markTargetId, out _, 90))
                {
                    return Fail(state, rng, failure ?? "Favored Enemy requires a target within 90 feet.");
                }

                if (!Spend("favored-enemy-1", 1))
                {
                    return Fail(state, rng, failure ?? "Favored Enemy has no uses remaining.");
                }

                AddEffect(CreateCombatFeatureEffect("favored-enemy-1", actor.Id, 600, markTargetId.ToString()));
                events.Add(new CombatEvent("feature_activated", actor.Id, markTargetId, null, "Favored Enemy"));
                break;

            case "tireless-10":
                if (!Spend("tireless-10", 1))
                {
                    return Fail(state, rng, failure ?? "Tireless has no uses remaining.");
                }

                var tirelessChar = CurrentActor().Character!;
                var (tirelessRoll, tirelessRng) = rng.Roll(DiceExpression.Parse("1d8"));
                rng = tirelessRng;
                var tirelessTemp = Math.Max(1, tirelessRoll.Total + tirelessChar.AbilityScores.Modifier(Ability.Wisdom));
                var tirelessActor = CurrentActor() with
                {
                    TempHp = Math.Max(CurrentActor().TempHp, tirelessTemp),
                    Exhaustion = Math.Max(0, CurrentActor().Exhaustion - 1),
                };
                UpdateActor(tirelessActor);
                events.Add(new CombatEvent("feature_activated", actor.Id, actor.Id, tirelessTemp, "Tireless"));
                break;

            case "natures-veil-14":
                if (!Spend("natures-veil-14", 1))
                {
                    return Fail(state, rng, failure ?? "Nature's Veil has no uses remaining.");
                }

                var veilActor = CurrentActor();
                if (veilActor.Character is not null)
                {
                    var veilChar = veilActor.Character with
                    {
                        ActiveEffects = ActiveEffectRules.Apply(veilActor.Character.ActiveEffects, new ActiveEffect
                        {
                            Id = ClassFeatureRules.FeatureEffectId("natures-veil-14"),
                            SourceId = actor.Id.ToString(),
                            ConditionId = "invisible",
                            Duration = new EffectDuration(DurationType.Rounds, 2, DurationBoundary.RoundTick),
                        }),
                    };
                    veilActor = veilActor with { Character = veilChar };
                }

                veilActor = StealthRules.ApplyHiddenEffect(veilActor);
                UpdateActor(veilActor);
                state = state.WithHiddenCreature(actor.Id, 15 + veilActor.Character!.AbilityScores.Modifier(Ability.Wisdom));
                events.Add(new CombatEvent("hidden", actor.Id, null, 15 + veilActor.Character.AbilityScores.Modifier(Ability.Wisdom), "feature"));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Nature's Veil"));
                break;

            case "superior-hunters-defense":
                AddEffect(CreateCombatFeatureEffect("superior-hunters-defense", actor.Id, 2));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Superior Hunter's Defense"));
                break;

            case "cunning-action-2":
                if (option is null or "dash")
                {
                    var allowance = state.Allowances[actor.Id];
                    state = WithAllowances(state, actor.Id, allowance with { MovementFeet = allowance.MovementFeet + CurrentActor().Speed });
                    events.Add(new CombatEvent("dashed", actor.Id));
                    events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Cunning Action: Dash"));
                }
                else if (option == "disengage")
                {
                    UpdateActor(CurrentActor() with { IsDisengaged = true });
                    events.Add(new CombatEvent("disengaged", actor.Id));
                    events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Cunning Action: Disengage"));
                }
                else if (option == "hide")
                {
                    var allowance = state.Allowances[actor.Id];
                    state = WithAllowances(state, actor.Id, allowance with { BonusActions = allowance.BonusActions + 1 });
                    var hideResult = ResolveHide(state, CurrentActor(), context, rng, bonusAction: true);
                    return hideResult;
                }
                else
                {
                    return Fail(state, rng, $"Unsupported Cunning Action option '{action.FeatureOptionId}'.");
                }

                break;

            case "steady-aim-3":
                AddEffect(CreateCombatFeatureEffect("steady-aim-3", actor.Id, 1));
                if (state.Allowances.TryGetValue(actor.Id, out var aimAllowance))
                {
                    state = WithAllowances(state, actor.Id, aimAllowance with { MovementFeet = 0 });
                }

                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Steady Aim"));
                break;

            case "fast-hands":
                if (option is null or "utilize")
                {
                    if (state.Allowances.TryGetValue(actor.Id, out var fastAllowance))
                    {
                        state = WithAllowances(state, actor.Id, fastAllowance with { Actions = fastAllowance.Actions + 1 });
                    }

                    var utilize = ResolveUtilize(state, CurrentActor(), action, context, rng);
                    return utilize;
                }

                return Fail(state, rng, "Fast Hands can utilize an object during combat; pickpocketing and tool interactions are used in exploration.");

            case "stroke-of-luck-20":
                if (!Spend("stroke-of-luck-20", 1))
                {
                    return Fail(state, rng, failure ?? "Stroke of Luck has no uses remaining.");
                }

                AddEffect(CreateCombatFeatureEffect("stroke-of-luck-20", actor.Id, 2));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Stroke of Luck"));
                break;

            case "innate-sorcery-1":
                if (!Spend("innate-sorcery-1", 1))
                {
                    return Fail(state, rng, failure ?? "Innate Sorcery has no uses remaining.");
                }

                AddEffect(CreateCombatFeatureEffect("innate-sorcery-1", actor.Id, 10));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Innate Sorcery"));
                break;

            case "font-of-magic-2":
                var sorcerer = CurrentActor().Character!;
                var fontOption = option ?? "create-slot";
                var slotLevel = action.FeatureSlotLevels?.FirstOrDefault() ?? 1;
                var fontUpdated = sorcerer;
                if (fontOption == "create-slot")
                {
                    if (!ClassFeatureRules.TryFontOfMagicCreateSlot(sorcerer, content, slotLevel, out fontUpdated, out var fontError))
                    {
                        return Fail(state, rng, fontError ?? "Font of Magic failed.");
                    }
                }
                else if (fontOption == "convert-slot")
                {
                    if (!ClassFeatureRules.TryFontOfMagicConvertSlot(sorcerer, content, slotLevel, out fontUpdated, out var fontError))
                    {
                        return Fail(state, rng, fontError ?? "Font of Magic failed.");
                    }
                }
                else
                {
                    return Fail(state, rng, $"Unsupported Font of Magic option '{action.FeatureOptionId}'.");
                }

                UpdateActor(CurrentActor() with { Character = fontUpdated });
                events.Add(new CombatEvent("feature_activated", actor.Id, null, slotLevel, $"Font of Magic ({fontOption})"));
                break;

            case "sorcery-incarnate-7":
                var incarnateActor = CurrentActor();
                var innateRemaining = ClassFeatureRules.GetRemainingResourceUses(incarnateActor.Character!, content, "innate-sorcery-1") ?? 0;
                if (innateRemaining > 0)
                {
                    if (!Spend("innate-sorcery-1", 1))
                    {
                        return Fail(state, rng, failure ?? "Innate Sorcery has no uses remaining.");
                    }
                }
                else
                {
                    var charAfterIncarnate = CurrentActor().Character!;
                    if (!ClassFeatureRules.TrySpendResource(charAfterIncarnate, content, ClassFeatureRules.SorceryPointsResource, 2, out var spSpent, out var spError))
                    {
                        return Fail(state, rng, spError ?? "Not enough Sorcery Points.");
                    }

                    UpdateActor(CurrentActor() with { Character = spSpent });
                }

                AddEffect(CreateCombatFeatureEffect("innate-sorcery-1", actor.Id, 10));
                AddEffect(CreateCombatFeatureEffect("sorcery-incarnate-7", actor.Id, 10));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Sorcery Incarnate"));
                break;

            case "dragon-wings":
                if (!Spend("dragon-wings", 1))
                {
                    return Fail(state, rng, failure ?? "Dragon Wings has no uses remaining.");
                }

                AddEffect(CreateCombatFeatureEffect("dragon-wings", actor.Id, 10));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Dragon Wings"));
                break;

            case "magical-cunning-2":
            case "contact-patron-9":
                return Fail(state, rng, $"{definition.Name} is used outside combat.");

            case "overchannel":
                if (!Spend("overchannel", 1))
                {
                    return Fail(state, rng, failure ?? "Overchannel has no uses remaining.");
                }

                AddEffect(CreateCombatFeatureEffect("overchannel", actor.Id, 2));
                events.Add(new CombatEvent("feature_activated", actor.Id, null, null, "Overchannel"));
                break;

            default:
                return Fail(state, rng, $"Feature '{featureId}' has no combat activation handler.");
        }

        if (!string.IsNullOrWhiteSpace(failure))
        {
            return Fail(state, rng, failure);
        }

        state = CheckCombatEnd(state);
        return new CombatResult(state, rng, true, null, events);
    }

    private static ActiveEffect CreateCombatFeatureEffect(string featureId, Guid sourceId, int durationRounds = 0, string? variant = null)
        => ClassFeatureRules.CreateFeatureEffect(featureId, sourceId, durationRounds, variant);

    private static bool IsWearingHeavyArmor(CombatantState actor, GameContent content)
    {
        if (actor.Character is null)
        {
            return false;
        }

        foreach (var entry in InventoryRules.GetEquippedEntries(actor.Character.Inventory, EquipmentSlot.Armor))
        {
            if (content.Items.TryGetValue(entry.ItemId, out var item) &&
                string.Equals(item.Mechanics?.Armor?.ArmorType, "Heavy", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUndead(CombatantState combatant, GameContent content)
        => !string.IsNullOrWhiteSpace(combatant.MonsterId) &&
           content.Monsters.TryGetValue(combatant.MonsterId, out var monster) &&
           monster.Type == CreatureType.Undead;

    private static CombatState ApplyOpenHandTechnique(
        CombatState state,
        Guid targetId,
        Guid actorId,
        string? option,
        CombatContext context,
        ref RngState rng,
        List<CombatEvent> events)
    {
        if (!state.Combatants.TryGetValue(targetId, out var target) ||
            !state.Combatants.TryGetValue(actorId, out var actor) ||
            actor.Character is null ||
            target.IsDead ||
            target.Hp <= 0)
        {
            return state;
        }

        var content = context.Content;
        var dc = ClassFeatureRules.GetFeatureSaveDc(actor.Character, Ability.Wisdom);
        var choice = (option ?? "topple").Trim().ToLowerInvariant();
        if (choice == "addle")
        {
            var effect = ClassFeatureRules.CreateFeatureEffect("addle", actorId, 2);
            var updated = target with { ActiveEffects = ActiveEffectRules.Apply(target.ActiveEffects, effect) };
            events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "addled"));
            return ReplaceCombatant(state, updated);
        }

        if (choice == "push")
        {
            var save = RollSavingThrow(target, Ability.Strength, dc, content, rng);
            rng = save.Rng;
            events.Add(new CombatEvent("saving_throw", targetId, actorId, save.Total, save.Success ? "success" : "failure"));
            if (save.Success)
            {
                return state;
            }

            var dx = Math.Sign(target.Position.X - actor.Position.X);
            var dy = Math.Sign(target.Position.Y - actor.Position.Y);
            var position = target.Position;
            for (var step = 0; step < 3; step++)
            {
                var next = new GridPosition(position.X + dx, position.Y + dy, position.Z);
                var blocked = context.Scene is { } scene &&
                    (next.X < 0 || next.Y < 0 || next.X >= scene.Width || next.Y >= scene.Height || ExplorationRules.IsBlockingTerrain(scene, next.X, next.Y, next.Z));
                var occupied = state.Combatants.Values.Any(c =>
                    c.Id != targetId && !c.IsDead && c.Hp > 0 && c.Position.X == next.X && c.Position.Y == next.Y && c.Position.Z == next.Z);
                if (blocked || occupied)
                {
                    break;
                }

                position = next;
            }

            events.Add(new CombatEvent("feature_activated", actorId, targetId, null, "Open Hand Technique: Push"));
            return ReplaceCombatant(state, target with { Position = position });
        }

        var dexSave = RollSavingThrow(target, Ability.Dexterity, dc, content, rng);
        rng = dexSave.Rng;
        events.Add(new CombatEvent("saving_throw", targetId, actorId, dexSave.Total, dexSave.Success ? "success" : "failure"));
        if (!dexSave.Success)
        {
            events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "prone"));
            return ReplaceCombatant(state, ApplyCondition(target, "prone", actorId, 10, content, persistent: true));
        }

        return state;
    }

    private static void ApplyPaladinAbjure(CombatantState? target, ref CombatState state, CombatantState actor, GameContent content, ref RngState rng, List<CombatEvent> events)
    {
        if (target is null || target.IsDead || target.Hp <= 0)
        {
            return;
        }

        var dc = ClassFeatureRules.GetFeatureSaveDc(actor.Character!, Ability.Charisma);
        var save = RollSavingThrow(target, Ability.Wisdom, dc, content, rng);
        rng = save.Rng;
        events.Add(new CombatEvent("saving_throw", target.Id, actor.Id, save.Total, save.Success ? "success" : "failure"));
        if (!save.Success && state.Combatants.TryGetValue(target.Id, out var live))
        {
            state = ReplaceCombatant(state, ApplyCondition(live, "frightened", actor.Id, 10, content));
            events.Add(new CombatEvent("condition_applied", actor.Id, target.Id, null, "frightened"));
        }
    }

    private static Character TryAddLevelOneSlot(Character character, GameContent content, string classId, out bool added)
    {
        added = false;
        var max = ProgressionRules.GetClassSpellSlots(character, content, classId);
        if (!max.TryGetValue(1, out var maxCount))
        {
            return character;
        }

        var slots = new Dictionary<int, int>(character.Spellcasting.SlotsRemaining);
        slots.TryGetValue(1, out var current);
        if (current >= maxCount)
        {
            return character;
        }

        slots[1] = current + 1;
        added = true;
        return character with { Spellcasting = character.Spellcasting with { SlotsRemaining = slots } };
    }

    private static bool TryConsumeSlot(Character character, int level, out Character updated, out string? error)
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

    private static int GetActiveEffectRollBonus(IReadOnlyList<ActiveEffect> effects)
    {
        var bonus = 0;
        foreach (var effect in effects)
        {
            if (effect.Id.StartsWith("feature:bardic-inspiration-1", StringComparison.OrdinalIgnoreCase) ||
                effect.Id.StartsWith("feature:peerless-skill", StringComparison.OrdinalIgnoreCase) ||
                effect.Id.StartsWith("feature:tactical-mind-2", StringComparison.OrdinalIgnoreCase) ||
                effect.Id.StartsWith("feature:indomitable-one-use-9", StringComparison.OrdinalIgnoreCase) ||
                effect.Id.StartsWith("feature:cutting-words", StringComparison.OrdinalIgnoreCase))
            {
                bonus += effect.Modifiers.Sum(modifier => modifier.Bonus);
            }
        }

        return bonus;
    }

    private static int GetCriticalThreshold(CombatantState actor, GameContent content)
    {
        if (actor.Character is null)
        {
            return 20;
        }

        var effects = CharacterEffectRules.Derive(actor.Character, content);
        if (effects.HasPassiveFeature("superior-critical"))
        {
            return 18;
        }

        return effects.HasPassiveFeature("improved-critical") ? 19 : 20;
    }

    private static bool IsCunningStrikeRider(string optionId)
        => CunningStrikeRiders.Contains(optionId, StringComparer.OrdinalIgnoreCase);

    private static int GetCunningStrikeDiceCost(IReadOnlyList<string>? options)
    {
        if (options is null || options.Count == 0)
        {
            return 0;
        }

        var cost = 0;
        foreach (var option in options)
        {
            cost += option.ToLowerInvariant() switch
            {
                "cunning-poison" or "cunning-trip" or "cunning-withdraw" or "cunning-stealth-attack" => 1,
                "cunning-daze" => 2,
                "cunning-obscure" => 3,
                "cunning-knockout" => 6,
                _ => 0,
            };
        }

        return cost;
    }

    private static string? ValidateFeatureOnHitOptions(CombatantState actor, IReadOnlyList<string> optionIds, GameContent content)
    {
        if (actor.Character is null)
        {
            return "On-hit options require a player character.";
        }

        var character = actor.Character;
        var cunningCount = 0;
        var cunningCost = 0;
        foreach (var rawOption in optionIds)
        {
            var optionId = rawOption.Trim();
            if (IsCunningStrikeRider(optionId))
            {
                if (!ClassFeatureRules.HasFeature(character, content, "cunning-strike-5"))
                {
                    return "Cunning Strike is not unlocked.";
                }

                cunningCount++;
                cunningCost += GetCunningStrikeDiceCost(new[] { optionId });
                if (optionId.Equals("cunning-poison", StringComparison.OrdinalIgnoreCase) &&
                    !InventoryRules.GetCarriedToolProficiencyIds(character.Inventory, content.Items).Contains("poisoners-kit"))
                {
                    return "Cunning Strike: Poison requires a Poisoner's Kit.";
                }

                if (optionId is "cunning-daze" or "cunning-knockout" or "cunning-obscure" &&
                    !ClassFeatureRules.HasFeature(character, content, "devious-strikes-14"))
                {
                    return $"{optionId} requires Devious Strikes.";
                }

                if (optionId.Equals("cunning-stealth-attack", StringComparison.OrdinalIgnoreCase) &&
                    !ClassFeatureRules.HasFeature(character, content, "supreme-sneak"))
                {
                    return "Stealth Attack requires Supreme Sneak.";
                }

                continue;
            }

            if (!ClassFeatureRules.HasOnHitRuntime(optionId))
            {
                continue;
            }

            switch (optionId.ToLowerInvariant())
            {
                case "stunning-strike-5":
                    if (!ClassFeatureRules.HasFeature(character, content, "stunning-strike-5"))
                    {
                        return "Stunning Strike is not unlocked.";
                    }

                    if (ClassFeatureRules.GetRemainingResourceUses(character, content, ClassFeatureRules.FocusResource) is < 1)
                    {
                        return "Stunning Strike requires 1 Focus Point.";
                    }

                    break;
                case "quivering-palm":
                    if (!ClassFeatureRules.HasFeature(character, content, "quivering-palm"))
                    {
                        return "Quivering Palm is not unlocked.";
                    }

                    if (ClassFeatureRules.GetRemainingResourceUses(character, content, ClassFeatureRules.FocusResource) is < 4)
                    {
                        return "Quivering Palm requires 4 Focus Points.";
                    }

                    break;
                case "paladins-smite-2":
                    if (!ClassFeatureRules.HasFeature(character, content, "paladins-smite-2"))
                    {
                        return "Paladin's Smite is not unlocked.";
                    }

                    break;
                case "hurl-through-hell":
                    if (!ClassFeatureRules.HasFeature(character, content, "hurl-through-hell"))
                    {
                        return "Hurl Through Hell is not unlocked.";
                    }

                    if (ClassFeatureRules.GetRemainingResourceUses(character, content, "hurl-through-hell") is < 1)
                    {
                        return "Hurl Through Hell has no uses remaining.";
                    }

                    break;
                case "brutal-strike-9":
                    if (!ClassFeatureRules.HasFeature(character, content, "brutal-strike-9"))
                    {
                        return "Brutal Strike is not unlocked.";
                    }

                    if (!ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "rage-1"))
                    {
                        return "Brutal Strike requires active Rage.";
                    }

                    break;
            }
        }

        if (cunningCount > 0)
        {
            var maxEffects = ClassFeatureRules.HasFeature(character, content, "improved-cunning-strike-11") ? 2 : 1;
            if (cunningCount > maxEffects)
            {
                return $"You can apply at most {maxEffects} Cunning Strike effect(s) to one Sneak Attack.";
            }

            var rogueLevel = ClassFeatureRules.GetClassLevel(character, "rogue");
            var diceCount = Math.Clamp((Math.Max(1, rogueLevel) + 1) / 2, 1, 10);
            if (cunningCost > diceCount)
            {
                return $"Cunning Strike costs {cunningCost} Sneak Attack dice, but you only have {diceCount}.";
            }
        }

        return null;
    }

    private static CombatState ApplyFeatureOnHitOptions(
        CombatState state,
        Guid actorId,
        Guid targetId,
        IReadOnlyList<string> optionIds,
        CombatAction action,
        bool isCrit,
        CombatContext context,
        ref RngState rng,
        List<CombatEvent> events,
        ref int totalDamage)
    {
        var content = context.Content;
        if (!state.Combatants.TryGetValue(actorId, out var actor) || actor.Character is null)
        {
            return state;
        }

        foreach (var rawOption in optionIds)
        {
            var optionId = rawOption.Trim().ToLowerInvariant();
            if (!state.Combatants.TryGetValue(actorId, out actor) || actor.Character is null)
            {
                break;
            }

            if (!state.Combatants.TryGetValue(targetId, out var target))
            {
                break;
            }

            if (IsCunningStrikeRider(optionId) && !string.Equals(optionId, "cunning-stealth-attack", StringComparison.OrdinalIgnoreCase))
            {
                var dc = 8 + ProficiencyBonus.ForLevel(actor.Character.Level) + actor.AbilityScores.Modifier(Ability.Dexterity);
                if (optionId == "cunning-poison")
                {
                    if (!target.IsDead && target.Hp > 0)
                    {
                        state = ReplaceCombatant(state, ApplyCondition(target, "poisoned", actorId, 10, content));
                        events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "poisoned"));
                    }
                }
                else if (optionId == "cunning-trip")
                {
                    var save = RollSavingThrow(target, Ability.Dexterity, dc, content, rng);
                    rng = save.Rng;
                    events.Add(new CombatEvent("saving_throw", targetId, actorId, save.Total, save.Success ? "success" : "failure"));
                    if (!save.Success && state.Combatants.TryGetValue(targetId, out var liveTrip))
                    {
                        state = ReplaceCombatant(state, ApplyCondition(liveTrip, "prone", actorId, 10, content, persistent: true));
                        events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "prone"));
                    }
                }
                else if (optionId == "cunning-withdraw")
                {
                    if (state.Allowances.TryGetValue(actorId, out var allowance))
                    {
                        state = WithAllowances(state, actorId, allowance with { MovementFeet = allowance.MovementFeet + (actor.Speed / 2) });
                    }

                    state = ReplaceCombatant(state, actor with { IsDisengaged = true });
                    events.Add(new CombatEvent("feature_activated", actorId, null, null, "Cunning Strike: Withdraw"));
                }
                else if (optionId == "cunning-daze")
                {
                    var save = RollSavingThrow(target, Ability.Constitution, dc, content, rng);
                    rng = save.Rng;
                    events.Add(new CombatEvent("saving_throw", targetId, actorId, save.Total, save.Success ? "success" : "failure"));
                    if (!save.Success && state.Combatants.TryGetValue(targetId, out var liveDaze))
                    {
                        var effect = ClassFeatureRules.CreateFeatureEffect("dazed", actorId, 2);
                        state = ReplaceCombatant(state, liveDaze with { ActiveEffects = ActiveEffectRules.Apply(liveDaze.ActiveEffects, effect) });
                        events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "dazed"));
                    }
                }
                else if (optionId == "cunning-knockout")
                {
                    var save = RollSavingThrow(target, Ability.Constitution, dc, content, rng);
                    rng = save.Rng;
                    events.Add(new CombatEvent("saving_throw", targetId, actorId, save.Total, save.Success ? "success" : "failure"));
                    if (!save.Success && state.Combatants.TryGetValue(targetId, out var liveKnockout))
                    {
                        state = ReplaceCombatant(state, ApplyCondition(liveKnockout, "unconscious", actorId, 10, content));
                        events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "unconscious"));
                    }
                }
                else if (optionId == "cunning-obscure")
                {
                    var save = RollSavingThrow(target, Ability.Dexterity, dc, content, rng);
                    rng = save.Rng;
                    events.Add(new CombatEvent("saving_throw", targetId, actorId, save.Total, save.Success ? "success" : "failure"));
                    if (!save.Success && state.Combatants.TryGetValue(targetId, out var liveObscure))
                    {
                        state = ReplaceCombatant(state, ApplyCondition(liveObscure, "blinded", actorId, 2, content));
                        events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "blinded"));
                    }
                }

                continue;
            }

            if (optionId == "cunning-stealth-attack")
            {
                var stealthActor = state.Combatants[actorId];
                var stealthEffect = ClassFeatureRules.CreateFeatureEffect("supreme-sneak", actorId, 1);
                state = ReplaceCombatant(state, stealthActor with { ActiveEffects = ActiveEffectRules.Apply(stealthActor.ActiveEffects, stealthEffect) });
                events.Add(new CombatEvent("feature_activated", actorId, null, null, "Stealth Attack"));
                continue;
            }

            if (optionId == "stunning-strike-5")
            {
                if (!ClassFeatureRules.TrySpendResource(actor.Character, content, ClassFeatureRules.FocusResource, 1, out var spent, out _))
                {
                    continue;
                }

                state = ReplaceCombatant(state, actor with { Character = spent });
                actor = state.Combatants[actorId];
                var dc = ClassFeatureRules.GetFeatureSaveDc(actor.Character!, Ability.Wisdom);
                var save = RollSavingThrow(target, Ability.Constitution, dc, content, rng);
                rng = save.Rng;
                events.Add(new CombatEvent("saving_throw", targetId, actorId, save.Total, save.Success ? "success" : "failure"));
                if (!save.Success && state.Combatants.TryGetValue(targetId, out var liveStun))
                {
                    state = ReplaceCombatant(state, ApplyCondition(liveStun, "stunned", actorId, 1, content));
                    events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "stunned"));
                }

                events.Add(new CombatEvent("feature_activated", actorId, targetId, null, "Stunning Strike"));
                continue;
            }

            if (optionId == "quivering-palm")
            {
                if (!ClassFeatureRules.TrySpendResource(actor.Character, content, ClassFeatureRules.FocusResource, 4, out var spent, out _))
                {
                    continue;
                }

                state = ReplaceCombatant(state, actor with { Character = spent });
                if (state.Combatants.TryGetValue(targetId, out var palmTarget))
                {
                    var effect = ClassFeatureRules.CreateFeatureEffect("quivering-palm", actorId);
                    state = ReplaceCombatant(state, palmTarget with { ActiveEffects = ActiveEffectRules.Apply(palmTarget.ActiveEffects, effect) });
                    events.Add(new CombatEvent("feature_activated", actorId, targetId, null, "Quivering Palm"));
                }

                continue;
            }

            if (optionId == "paladins-smite-2")
            {
                var smiter = actor;
                var smiteChar = smiter.Character!;
                var slotLevel = 0;
                if (ClassFeatureRules.GetRemainingResourceUses(smiteChar, content, "paladins-smite-2") is > 0 &&
                    ClassFeatureRules.TrySpendResource(smiteChar, content, "paladins-smite-2", 1, out var afterFree, out _))
                {
                    smiteChar = afterFree;
                    slotLevel = 1;
                }
                else
                {
                    var availableSlot = OptionMechanicsRules.FindLowestRemainingSpellSlotLevel(smiteChar);
                    if (availableSlot is null || !OptionMechanicsRules.TrySpendSpellSlot(smiteChar, availableSlot.Value, out var afterSlot))
                    {
                        continue;
                    }

                    smiteChar = afterSlot;
                    slotLevel = availableSlot.Value;
                }

                state = ReplaceCombatant(state, smiter with { Character = smiteChar });
                var smiteExpression = new DiceExpression(1 + slotLevel, 8, 0);
                if (isCrit)
                {
                    smiteExpression = smiteExpression with { Count = smiteExpression.Count * 2 };
                }

                var (smiteRoll, smiteRng) = rng.Roll(smiteExpression);
                rng = smiteRng;
                state = ApplyDamageToState(state, targetId, smiteRoll.Total, DamageType.Radiant, content, out var smiteTaken, events);
                totalDamage += smiteTaken;
                events.Add(new CombatEvent("option_damage", actorId, targetId, smiteTaken, "paladins-smite:Radiant"));
                events.Add(new CombatEvent("feature_activated", actorId, targetId, smiteTaken, "Paladin's Smite"));
                continue;
            }

            if (optionId == "hurl-through-hell")
            {
                if (!ClassFeatureRules.TrySpendResource(actor.Character, content, "hurl-through-hell", 1, out var spent, out _))
                {
                    continue;
                }

                state = ReplaceCombatant(state, actor with { Character = spent });
                var (hellRoll, hellRng) = rng.Roll(new DiceExpression(8, 10, 0));
                rng = hellRng;
                state = ApplyDamageToState(state, targetId, hellRoll.Total, DamageType.Psychic, content, out var hellTaken, events);
                totalDamage += hellTaken;
                events.Add(new CombatEvent("damage", actorId, targetId, hellTaken, "Psychic"));
                if (state.Combatants.TryGetValue(targetId, out var hellTarget) && !hellTarget.IsDead && hellTarget.Hp > 0)
                {
                    state = ReplaceCombatant(state, ApplyCondition(hellTarget, "incapacitated", actorId, 1, content));
                    events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "incapacitated"));
                }

                events.Add(new CombatEvent("feature_activated", actorId, targetId, hellTaken, "Hurl Through Hell"));
                continue;
            }

            if (optionId == "brutal-strike-9" && ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "rage-1"))
            {
                var (brutalRoll, brutalRng) = rng.Roll(new DiceExpression(1, 10, 0));
                rng = brutalRng;
                state = ApplyDamageToState(state, targetId, brutalRoll.Total, DamageType.Bludgeoning, content, out var brutalTaken, events);
                totalDamage += brutalTaken;
                events.Add(new CombatEvent("feature_damage", actorId, targetId, brutalTaken, "Brutal Strike"));
            }
        }

        return state;
    }
}

// <copyright file="CombatRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Pure SRD 5.2.1 combat rules: initiative, turns, allowances, attacks, saves, damage, conditions, death, spells, and grid movement (ADR 0009).
/// </summary>
public static class CombatRules
{
    /// <summary>
    /// Starts a combat encounter from the active party and spawned monsters, rolling initiative deterministically.
    /// </summary>
    /// <param name="gameState">Game state (supplies active party, characters, positions, and RNG).</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="monsters">Monster spawn requests.</param>
    /// <param name="surprised">Optional surprise flags by character id.</param>
    /// <returns>Started combat state, RNG state, and events.</returns>
    public static CombatStartResult StartCombat(
        GameState gameState,
        GameContent content,
        IReadOnlyList<MonsterSpawn> monsters,
        IReadOnlyDictionary<Guid, bool>? surprised = null)
    {
        ArgumentNullException.ThrowIfNull(gameState);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(monsters);
        var rng = gameState.Rng;
        var events = new List<CombatEvent>();
        var combatants = new Dictionary<Guid, CombatantState>();
        var playerIds = gameState.Party.Active.Count > 0
            ? gameState.Party.Active.Select(m => m.CharacterId).ToArray()
            : gameState.Characters.Keys.ToArray();
        foreach (var characterId in playerIds)
        {
            if (!gameState.Characters.TryGetValue(characterId, out var character))
            {
                continue;
            }

            var combatant = BuildPlayerCombatant(character, content, gameState.Exploration);
            var isSurprised = surprised is not null && surprised.TryGetValue(characterId, out var flag) && flag;
            var dexModifier = character.AbilityScores.Modifier(Ability.Dexterity);
            var (roll, nextRng) = rng.RollD20(isSurprised ? AdvantageState.Disadvantage : AdvantageState.Normal, dexModifier - (character.Exhaustion * 2));
            rng = nextRng;
            combatant = combatant with { Initiative = roll.Total };
            combatants[combatant.Id] = combatant;
            events.Add(new CombatEvent("initiative_rolled", combatant.Id, null, roll.Total, isSurprised ? "surprised" : null));
        }

        foreach (var spawn in monsters)
        {
            if (!content.Monsters.TryGetValue(spawn.MonsterId, out var monster))
            {
                return new CombatStartResult(new CombatState(Guid.NewGuid()), rng, false, $"Unknown monster '{spawn.MonsterId}'.");
            }

            var combatant = BuildMonsterCombatant(monster, spawn);
            var dexModifier = monster.AbilityScores.Modifier(Ability.Dexterity);
            var (roll, nextRng) = rng.RollD20(spawn.Surprised == true ? AdvantageState.Disadvantage : AdvantageState.Normal, dexModifier);
            rng = nextRng;
            combatant = combatant with { Initiative = roll.Total };
            combatants[combatant.Id] = combatant;
            events.Add(new CombatEvent("initiative_rolled", combatant.Id, null, roll.Total));
        }

        if (combatants.Count == 0)
        {
            return new CombatStartResult(new CombatState(Guid.NewGuid()), rng, false, "No combatants available.");
        }

        var ordered = combatants.Values
            .OrderByDescending(c => c.Initiative)
            .ThenByDescending(c => c.AbilityScores.Modifier(Ability.Dexterity))
            .ThenBy(c => c.Id)
            .Select(c => c.Id)
            .ToArray();
        var allowances = combatants.Keys.ToDictionary(id => id, _ => CombatantAllowances.None);
        var firstActor = combatants[ordered[0]];
        allowances[firstActor.Id] = CombatantAllowances.ForTurn(EffectiveSpeed(firstActor, content));
        var combat = new CombatState(Guid.NewGuid())
        {
            SceneId = gameState.CurrentSceneId,
            InitiativeOrder = ordered,
            CurrentTurnIndex = 0,
            Combatants = combatants,
            Allowances = allowances,
            Phase = CombatPhase.Active,
        };
        combat = CheckCombatEnd(combat);
        events.Add(new CombatEvent("combat_started", firstActor.Id, null, null, ordered.Length.ToString(CultureInfo.InvariantCulture)));
        return new CombatStartResult(combat, rng, true, null, events);
    }

    /// <summary>
    /// Applies one atomic combat action, returning updated state/events/RNG or an error without mutation.
    /// </summary>
    /// <param name="state">Current combat state.</param>
    /// <param name="action">Combat action.</param>
    /// <param name="context">Combat context/content.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Combat result.</returns>
    public static CombatResult Apply(
        CombatState state,
        CombatAction action,
        CombatContext context,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(context);
        if (state.Phase == CombatPhase.Ended)
        {
            return Fail(state, rng, "Combat has ended.");
        }

        if (!state.Combatants.TryGetValue(action.ActorId, out var actor))
        {
            return Fail(state, rng, $"Unknown combatant '{action.ActorId}'.");
        }

        if (action.Kind == CombatActionKind.EndTurn)
        {
            if (state.CurrentActorId != action.ActorId)
            {
                return Fail(state, rng, "It is not this combatant's turn.");
            }

            return AdvanceTurn(state, context.Content, rng);
        }

        if (state.CurrentActorId != action.ActorId)
        {
            return Fail(state, rng, "It is not this combatant's turn.");
        }

        if (actor.IsDead || actor.Hp <= 0 || IsIncapacitated(actor, context.Content))
        {
            return Fail(state, rng, "Actor cannot take actions.");
        }

        return action.Kind switch
        {
            CombatActionKind.Attack => ResolveAttack(state, actor, action, context, rng),
            CombatActionKind.Move => ResolveMove(state, actor, action, context, rng),
            CombatActionKind.Dash => ResolveDash(state, actor, rng),
            CombatActionKind.Disengage => ResolveDisengage(state, actor, rng),
            CombatActionKind.Dodge => ResolveDodge(state, actor, rng),
            CombatActionKind.Help => ResolveHelp(state, actor, action, rng),
            CombatActionKind.Grapple => ResolveGrappleOrShove(state, actor, action, context, rng, prone: false),
            CombatActionKind.Shove => ResolveGrappleOrShove(state, actor, action, context, rng, prone: true),
            CombatActionKind.CastSpell => ResolveCastSpell(state, actor, action, context, rng),
            _ => Fail(state, rng, "Unsupported combat action."),
        };
    }

    /// <summary>
    /// Gets updated canonical character states for player characters after combat.
    /// </summary>
    /// <param name="state">Combat state.</param>
    /// <returns>Updated characters keyed by character id.</returns>
    public static IReadOnlyDictionary<Guid, Character> GetCharacterUpdates(CombatState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Combatants.Values
            .Where(c => c.IsPlayerCharacter && c.Character is not null)
            .ToDictionary(c => c.Id, c => c.Character!);
    }

    private static CombatantState BuildPlayerCombatant(Character character, GameContent content, ExplorationState? exploration)
    {
        var sheet = CharacterSheet.FromCharacter(character, content);
        var effects = sheet.Effects ?? CharacterEffectRules.Derive(character, content);
        var derived = sheet.Proficiencies;
        var pb = ProficiencyBonus.ForLevel(character.Level);
        var savingBonuses = Enum.GetValues<Ability>().ToDictionary(
            ability => ability,
            ability => character.AbilityScores.Modifier(ability)
                + (derived.SavingThrows.Contains(ability) ? pb : 0)
                + GetEffectBonus(effects.SaveBonuses, ability.ToString()));
        var species = content.Species.GetValueOrDefault(character.SpeciesId);
        var position = exploration is not null && exploration.Positions.TryGetValue(character.Id, out var pos) ? pos : new GridPosition(0, 0);
        var armorClass = sheet.ArmorClass ?? InventoryRules.GetArmorClass(character.Inventory, content.Items, character.AbilityScores);
        return new CombatantState
        {
            Id = character.Id,
            Name = character.Name,
            Team = "party",
            IsPlayerCharacter = true,
            Character = character,
            Hp = character.CurrentHp,
            MaxHp = character.MaxHp,
            TempHp = character.TemporaryHp,
            ArmorClass = armorClass,
            Speed = (species?.Speed ?? 30) + effects.SpeedBonus,
            Size = species?.Size ?? Size.Medium,
            AbilityScores = character.AbilityScores,
            SavingThrowBonuses = savingBonuses,
            Resistances = ParseDamageTypes(effects.Resistances),
            Immunities = ParseDamageTypes(effects.Immunities),
            ConditionImmunities = effects.ConditionImmunities.ToArray(),
            ActiveEffects = character.ActiveEffects,
            Exhaustion = character.Exhaustion,
            Position = position,
        };
    }

    private static int GetEffectBonus(IReadOnlyDictionary<string, int> bonuses, string key)
    {
        var total = 0;
        if (bonuses.TryGetValue(key, out var specific))
        {
            total += specific;
        }

        if (bonuses.TryGetValue("*", out var all))
        {
            total += all;
        }

        return total;
    }

    private static DamageType[] ParseDamageTypes(IReadOnlySet<string> values)
    {
        var types = new List<DamageType>();
        foreach (var value in values)
        {
            if (Enum.TryParse<DamageType>(value, ignoreCase: true, out var parsed) && !types.Contains(parsed))
            {
                types.Add(parsed);
            }
        }

        return types.ToArray();
    }

    private static CombatantState BuildMonsterCombatant(MonsterDefinition monster, MonsterSpawn spawn)
    {
        var saves = Enum.GetValues<Ability>().ToDictionary(
            ability => ability,
            ability => monster.SavingThrows.TryGetValue(ability, out var bonus) ? bonus : monster.AbilityScores.Modifier(ability));
        var hp = spawn.HpOverride ?? monster.HitPoints;
        return new CombatantState
        {
            Id = Guid.NewGuid(),
            Name = spawn.Name ?? monster.Name,
            Team = spawn.Team,
            MonsterId = monster.Id,
            Hp = hp,
            MaxHp = hp,
            ArmorClass = monster.ArmorClass,
            Speed = monster.Speed,
            Size = monster.Size,
            AbilityScores = monster.AbilityScores,
            SavingThrowBonuses = saves,
            Resistances = monster.Resistances.Types,
            Immunities = monster.Immunities.Types,
            ConditionImmunities = monster.ConditionImmunities.Types.Select(c => c.ToString()).ToArray(),
            Position = spawn.Position,
        };
    }

    private static CombatResult ResolveAttack(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) || allowances.Actions < 1)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        if (action.TargetId is not { } targetId || !state.Combatants.TryGetValue(targetId, out var target))
        {
            return Fail(state, rng, "Attack requires a valid target.");
        }

        if (target.IsDead)
        {
            return Fail(state, rng, "Target is already dead.");
        }

        var content = context.Content;
        int? attackBonus = action.AttackBonus;
        int? saveDc = action.SaveDC;
        Ability? saveAbility = action.SaveAbility;
        var halfOnSuccess = action.HalfDamageOnSuccess;
        var rangeFeet = action.RangeFeet;
        var damageParts = new List<CombatDamagePart>();
        if (action.DamageParts is not null)
        {
            damageParts.AddRange(action.DamageParts);
        }
        else if (action.DamageDice is { } singleDamage)
        {
            damageParts.Add(new CombatDamagePart(singleDamage.ToString(), action.DamageType ?? DamageType.Bludgeoning));
        }

        var conditions = new List<string>();
        if (!string.IsNullOrWhiteSpace(action.ConditionId))
        {
            conditions.Add(action.ConditionId!);
        }

        if (action.Conditions is not null)
        {
            conditions.AddRange(action.Conditions);
        }

        if (!string.IsNullOrWhiteSpace(action.ActionName))
        {
            var monsterAction = ResolveMonsterAction(actor, action.ActionName, content);
            if (monsterAction?.Mechanics is null)
            {
                return Fail(state, rng, $"Unknown or unstructured monster action '{action.ActionName}'.");
            }

            var mechanics = monsterAction.Mechanics;
            if (mechanics.SaveAbility is { } mechSaveAbility && mechanics.SaveDC is { } mechSaveDc)
            {
                saveAbility = mechSaveAbility;
                saveDc = mechSaveDc;
                halfOnSuccess = mechanics.HalfDamageOnSuccess;
            }
            else if (mechanics.AttackBonus is { } mechAttackBonus)
            {
                attackBonus = mechAttackBonus;
            }
            else
            {
                return Fail(state, rng, $"Action '{action.ActionName}' is not an attack or saving-throw action.");
            }

            damageParts.Clear();
            if (mechanics.Damage is not null)
            {
                foreach (var part in mechanics.Damage)
                {
                    damageParts.Add(new CombatDamagePart(part.Dice, part.DamageType, part.RequiresAdvantage));
                }
            }

            if (mechanics.Conditions is not null)
            {
                conditions.AddRange(mechanics.Conditions);
            }

            rangeFeet ??= mechanics.RangeNormalFeet ?? mechanics.ReachFeet;
        }
        WeaponMasteryProperty? activeMastery = null;
        ItemDefinition? activeWeaponDef = null;
        var weaponAbilityMod = 0;
        var weaponDamageType = DamageType.Bludgeoning;
        DiceExpression? weaponBaseDamage = null;

        if (actor.Character is not null && attackBonus is null && saveDc is null && damageParts.Count == 0)
        {
            var weapon = InventoryRules.GetEquippedWeapon(actor.Character.Inventory, content.Items);
            if (weapon is not null)
            {
                activeWeaponDef = weapon.Definition;
                weaponBaseDamage = weapon.Damage;
                weaponDamageType = weapon.DamageType;
                damageParts.Add(new CombatDamagePart(weapon.Damage.ToString(), weapon.DamageType));
                var strength = actor.AbilityScores.Modifier(Ability.Strength);
                var dexterity = actor.AbilityScores.Modifier(Ability.Dexterity);
                var weaponProps = weapon.Definition.Mechanics?.Weapon?.Properties ?? Array.Empty<WeaponProperty>();
                var category = weapon.Definition.Mechanics?.Weapon?.Category ?? string.Empty;
                var abilityMod = weaponProps.Contains(WeaponProperty.Finesse)
                    ? Math.Max(strength, dexterity)
                    : category.Contains("Ranged", StringComparison.OrdinalIgnoreCase) ? dexterity : strength;
                weaponAbilityMod = abilityMod;
                attackBonus = ProficiencyBonus.ForLevel(actor.Character.Level) + abilityMod;
                rangeFeet ??= weapon.Definition.Mechanics?.Weapon?.RangeNormalFeet ?? (weaponProps.Contains(WeaponProperty.Reach) ? 10 : 5);

                if (actor.Character.WeaponMasteries.Contains(weapon.Definition.Id, StringComparer.OrdinalIgnoreCase) &&
                    weapon.Definition.Mechanics?.Weapon?.MasteryProperty is { } mastery)
                {
                    activeMastery = mastery;
                }
            }
            else
            {
                var unarmed = new DiceExpression(1, 1, actor.AbilityScores.Modifier(Ability.Strength));
                damageParts.Add(new CombatDamagePart(unarmed.ToString(), DamageType.Bludgeoning));
                attackBonus = ProficiencyBonus.ForLevel(actor.Character.Level) + actor.AbilityScores.Modifier(Ability.Strength);
                rangeFeet ??= 5;
            }
        }
        else if (attackBonus is null && saveDc is null && damageParts.Count == 0)
        {
            return Fail(state, rng, "Attack parameters are required for this combatant.");
        }

        var distanceFeet = GridDistanceFeet(actor.Position, target.Position);
        var maxRange = rangeFeet ?? 5;
        if (distanceFeet > maxRange)
        {
            return Fail(state, rng, $"Target is out of range ({distanceFeet} ft > {maxRange} ft).");
        }

        allowances = allowances with { Actions = allowances.Actions - 1 };
        state = WithAllowances(state, actor.Id, allowances);
        if (saveDc is { } dc && saveAbility is { } ability)
        {
            return ResolveSavingThrowAction(state, actor, target, ability, dc, halfOnSuccess, damageParts, conditions, action.DurationRounds, context, rng);
        }

        var advantage = GetAttackAdvantage(actor, target, content);
        var effectiveBonus = (attackBonus ?? 0) - (actor.Exhaustion * 2);
        var actorEffects = actor.Character is not null
            ? CharacterEffectRules.Derive(actor.Character, content)
            : null;
        var weaponCategory = activeWeaponDef?.Mechanics?.Weapon?.Category;
        var isRangedWeapon = weaponCategory?.Contains("Ranged", StringComparison.OrdinalIgnoreCase) == true;
        if (actorEffects is not null)
        {
            effectiveBonus += GetEffectBonus(actorEffects.AttackBonuses, "all");
            if (activeWeaponDef is not null)
            {
                effectiveBonus += GetEffectBonus(actorEffects.AttackBonuses, "weapon")
                    + GetEffectBonus(actorEffects.AttackBonuses, isRangedWeapon ? "ranged" : "melee");
            }
            else
            {
                effectiveBonus += GetEffectBonus(actorEffects.AttackBonuses, "spell");
            }
        }
        var consumedVex = actor.VexTargetId == target.Id;
        var updatedActor = actor with
        {
            HasHelpAdvantage = false,
            HasSapDisadvantage = false,
            SapSourceId = null,
            VexTargetId = consumedVex ? null : actor.VexTargetId,
            VexSetRound = consumedVex ? null : actor.VexSetRound,
        };
        var (roll, nextRng) = rng.RollD20(advantage, effectiveBonus);
        var natural = roll.Rolls[0];
        var isCrit = natural == 20 || (IsParalyzedOrUnconscious(target, content) && distanceFeet <= 5);
        var isHit = natural != 1 && (natural == 20 || roll.Total >= target.ArmorClass);
        var events = new List<CombatEvent>
        {
            new("attack_roll", actor.Id, target.Id, roll.Total, isHit ? (isCrit ? "critical" : "hit") : "miss"),
        };
        state = ReplaceCombatant(state, updatedActor);
        var currentRng = nextRng;
        if (!isHit)
        {
            if (activeMastery == WeaponMasteryProperty.Graze && weaponAbilityMod > 0)
            {
                state = ApplyDamageToState(state, target.Id, weaponAbilityMod, weaponDamageType, content, out var grazeDamage);
                events.Add(new CombatEvent("damage", actor.Id, target.Id, grazeDamage, weaponDamageType.ToString()));
                events.Add(new CombatEvent("weapon_mastery", actor.Id, target.Id, grazeDamage, $"Graze: dealt {grazeDamage} {weaponDamageType} damage on miss"));
                state = CheckConcentrationOnDamage(state, target.Id, grazeDamage, content, ref currentRng, events);
            }

            if (activeMastery == WeaponMasteryProperty.Nick && activeWeaponDef is not null)
            {
                state = TryResolveNickExtraAttack(state, actor.Id, target.Id, activeWeaponDef, content, ref currentRng, events);
            }

            return new CombatResult(CheckCombatEnd(state), currentRng, true, null, events);
        }

        var totalDamage = 0;
        var flatDamageBonus = 0;
        if (actorEffects is not null)
        {
            flatDamageBonus += GetEffectBonus(actorEffects.DamageBonuses, "all");
            if (activeWeaponDef is not null)
            {
                flatDamageBonus += GetEffectBonus(actorEffects.DamageBonuses, "weapon")
                    + GetEffectBonus(actorEffects.DamageBonuses, isRangedWeapon ? "ranged" : "melee");
            }
            else
            {
                flatDamageBonus += GetEffectBonus(actorEffects.DamageBonuses, "spell");
            }
        }

        var appliedFlatBonus = false;
        foreach (var part in damageParts)
        {
            if (part.RequiresAdvantage && advantage != AdvantageState.Advantage)
            {
                continue;
            }

            var expression = DiceExpression.Parse(part.Dice);
            if (isCrit)
            {
                expression = expression with { Count = expression.Count * 2 };
            }

            var (damageRoll, afterDamage) = currentRng.Roll(expression);
            currentRng = afterDamage;
            var partDamage = damageRoll.Total;
            if (!appliedFlatBonus && flatDamageBonus != 0)
            {
                partDamage = Math.Max(0, partDamage + flatDamageBonus);
                appliedFlatBonus = true;
            }

            state = ApplyDamageToState(state, target.Id, partDamage, part.DamageType, content, out var damageTaken);
            totalDamage += damageTaken;
            events.Add(new CombatEvent("damage", actor.Id, target.Id, damageTaken, part.DamageType.ToString()));
        }

        foreach (var condition in conditions)
        {
            if (state.Combatants.TryGetValue(target.Id, out var liveTarget))
            {
                var withCondition = ApplyCondition(liveTarget, condition, actor.Id, action.DurationRounds ?? 10, content);
                state = ReplaceCombatant(state, withCondition);
            }
        }

        state = CheckConcentrationOnDamage(state, target.Id, totalDamage, content, ref currentRng, events);

        if (activeMastery is { } masteryHit && activeWeaponDef is not null)
        {
            state = ApplyHitWeaponMastery(
                state,
                actor.Id,
                target.Id,
                masteryHit,
                activeWeaponDef,
                weaponBaseDamage,
                weaponDamageType,
                weaponAbilityMod,
                totalDamage,
                maxRange,
                context,
                ref currentRng,
                events);
        }

        state = CheckCombatEnd(state);
        return new CombatResult(state, currentRng, true, null, events);
    }

    private static CombatResult ResolveSavingThrowAction(
        CombatState state,
        CombatantState actor,
        CombatantState target,
        Ability saveAbility,
        int saveDc,
        bool halfOnSuccess,
        IReadOnlyList<CombatDamagePart> damageParts,
        IReadOnlyList<string> conditions,
        int? durationRounds,
        CombatContext context,
        RngState rng)
    {
        var events = new List<CombatEvent>();
        var save = RollSavingThrow(target, saveAbility, saveDc, context.Content, rng);
        rng = save.Rng;
        events.Add(new CombatEvent("saving_throw", target.Id, null, save.Total, save.Success ? "success" : "failure"));
        var damageApplies = !save.Success || halfOnSuccess;
        var totalDamage = 0;
        if (damageApplies)
        {
            foreach (var part in damageParts)
            {
                var (damageRoll, afterDamage) = rng.Roll(DiceExpression.Parse(part.Dice));
                rng = afterDamage;
                var amount = save.Success ? damageRoll.Total / 2 : damageRoll.Total;
                state = ApplyDamageToState(state, target.Id, amount, part.DamageType, context.Content, out var damageTaken);
                totalDamage += damageTaken;
                events.Add(new CombatEvent("damage", actor.Id, target.Id, damageTaken, part.DamageType.ToString()));
            }
        }

        if (!save.Success)
        {
            foreach (var condition in conditions)
            {
                if (state.Combatants.TryGetValue(target.Id, out var liveTarget))
                {
                    state = ReplaceCombatant(state, ApplyCondition(liveTarget, condition, actor.Id, durationRounds ?? 10, context.Content));
                }
            }
        }

        state = CheckConcentrationOnDamage(state, target.Id, totalDamage, context.Content, ref rng, events);
        state = CheckCombatEnd(state);
        return new CombatResult(state, rng, true, null, events);
    }

    private static CombatResult ResolveMove(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng)
    {
        if (action.Destination is not { } destination)
        {
            return Fail(state, rng, "Move action requires a destination.");
        }

        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) || allowances.MovementFeet <= 0)
        {
            return Fail(state, rng, "No movement remaining.");
        }

        if (IsSpeedZero(actor, context.Content))
        {
            return Fail(state, rng, "Creature speed is 0.");
        }

        var distanceSquares = ChebyshevDistance(actor.Position, destination);
        if (distanceSquares <= 0)
        {
            return Fail(state, rng, "Destination is the current position.");
        }

        if (context.Scene is not null)
        {
            var terrain = ExplorationRules.GetCellTerrain(context.Scene, destination.X, destination.Y, destination.Z);
            if (ExplorationRules.IsBlockingTerrain(terrain))
            {
                return Fail(state, rng, "Destination is blocked.");
            }
        }

        var occupied = state.Combatants.Values.Any(c =>
            c.Id != actor.Id && !c.IsDead && c.Position.X == destination.X && c.Position.Y == destination.Y);
        if (occupied)
        {
            return Fail(state, rng, "Destination is occupied.");
        }

        var costFeet = distanceSquares * 5;
        if (context.Scene is not null)
        {
            var terrain = ExplorationRules.GetCellTerrain(context.Scene, destination.X, destination.Y, destination.Z);
            if (ExplorationRules.IsDifficultTerrain(terrain))
            {
                costFeet *= 2;
            }
        }

        if (costFeet > allowances.MovementFeet)
        {
            return Fail(state, rng, "Insufficient movement remaining.");
        }

        allowances = allowances with { MovementFeet = allowances.MovementFeet - costFeet };
        state = WithAllowances(state, actor.Id, allowances);
        state = ReplaceCombatant(state, actor with { Position = destination, IsDisengaged = false });
        return new CombatResult(state, rng, true, null, new[] { new CombatEvent("moved", actor.Id, null, costFeet, $"({destination.X},{destination.Y})") });
    }

    private static CombatResult ResolveDash(CombatState state, CombatantState actor, RngState rng)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) || allowances.Actions < 1)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        allowances = allowances with { Actions = allowances.Actions - 1, MovementFeet = allowances.MovementFeet + EffectiveSpeed(actor, null) };
        state = WithAllowances(state, actor.Id, allowances);
        return new CombatResult(state, rng, true, null, new[] { new CombatEvent("dashed", actor.Id, null, actor.Speed) });
    }

    private static CombatResult ResolveDisengage(CombatState state, CombatantState actor, RngState rng)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) || allowances.Actions < 1)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        state = WithAllowances(state, actor.Id, allowances with { Actions = allowances.Actions - 1 });
        state = ReplaceCombatant(state, actor with { IsDisengaged = true });
        return new CombatResult(state, rng, true, null, new[] { new CombatEvent("disengaged", actor.Id) });
    }

    private static CombatResult ResolveDodge(CombatState state, CombatantState actor, RngState rng)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) || allowances.Actions < 1)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        state = WithAllowances(state, actor.Id, allowances with { Actions = allowances.Actions - 1 });
        state = ReplaceCombatant(state, actor with { IsDodging = true });
        return new CombatResult(state, rng, true, null, new[] { new CombatEvent("dodging", actor.Id) });
    }

    private static CombatResult ResolveHelp(CombatState state, CombatantState actor, CombatAction action, RngState rng)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) || allowances.Actions < 1)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        if (action.TargetId is not { } targetId || !state.Combatants.TryGetValue(targetId, out var target) || target.IsDead)
        {
            return Fail(state, rng, "Help requires a valid ally target.");
        }

        if (target.Id == actor.Id)
        {
            return Fail(state, rng, "Help requires an ally other than yourself.");
        }

        if (!string.Equals(target.Team, actor.Team, StringComparison.OrdinalIgnoreCase))
        {
            return Fail(state, rng, "Help target must be an ally.");
        }

        state = WithAllowances(state, actor.Id, allowances with { Actions = allowances.Actions - 1 });
        state = ReplaceCombatant(state, target with { HasHelpAdvantage = true });
        return new CombatResult(state, rng, true, null, new[] { new CombatEvent("helped", actor.Id, target.Id) });
    }

    private static CombatResult ResolveGrappleOrShove(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng,
        bool prone)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) || allowances.Actions < 1)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        if (action.TargetId is not { } targetId || !state.Combatants.TryGetValue(targetId, out var target) || target.IsDead)
        {
            return Fail(state, rng, "Grapple/Shove requires a valid target.");
        }

        var dc = 8 + ProficiencyBonus.ForLevel(actor.Character?.Level ?? 1) + actor.AbilityScores.Modifier(Ability.Strength);
        var saveAbility = action.SaveAbility ?? Ability.Strength;
        state = WithAllowances(state, actor.Id, allowances with { Actions = allowances.Actions - 1 });
        var save = RollSavingThrow(target, saveAbility, dc, context.Content, rng);
        var events = new List<CombatEvent>
        {
            new(prone ? "shove" : "grapple", actor.Id, target.Id, dc, saveAbility.ToString()),
            new("saving_throw", target.Id, null, save.Total, save.Success ? "success" : "failure"),
        };
        if (!save.Success)
        {
            if (state.Combatants.TryGetValue(target.Id, out var liveTarget))
            {
                var conditionId = prone ? "prone" : "grappled";
                state = ReplaceCombatant(state, ApplyCondition(liveTarget, conditionId, actor.Id, 10, context.Content));
                events.Add(new CombatEvent("condition_applied", actor.Id, target.Id, null, conditionId));
            }
        }

        state = CheckCombatEnd(state);
        return new CombatResult(state, save.Rng, true, null, events);
    }

    private static CombatResult ResolveCastSpell(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng)
    {
        if (actor.Character is null || string.IsNullOrWhiteSpace(action.SpellId))
        {
            return Fail(state, rng, "Caster combatant and spell id are required.");
        }

        var content = context.Content;
        if (!content.Spells.TryGetValue(action.SpellId, out var spell))
        {
            return Fail(state, rng, $"Unknown spell '{action.SpellId}'.");
        }

        Guid? targetId = action.TargetId;
        if (targetId is null && spell.Mechanics?.Targeting.Kind is SpellTargetKind.Self or SpellTargetKind.Touch)
        {
            targetId = actor.Id;
        }

        var needsTarget = spell.Mechanics?.Effects.Any(e => e.Kind is "damage" or "healing" or "condition") == true;
        if (needsTarget && targetId is null)
        {
            return Fail(state, rng, "Spell requires a target.");
        }

        if (targetId is not null)
        {
            if (!state.Combatants.TryGetValue(targetId.Value, out var spellTarget))
            {
                return Fail(state, rng, "Spell target is invalid.");
            }

            var rangeError = ValidateSpellRange(spell, actor, spellTarget);
            if (rangeError is not null)
            {
                return Fail(state, rng, rangeError);
            }
        }

        var allowanceKind = spell.CastingTime.Type switch
        {
            ActionType.BonusAction => "bonus",
            ActionType.Reaction => "reaction",
            _ => "action",
        };
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances))
        {
            return Fail(state, rng, "No action allowances available.");
        }

        if ((allowanceKind == "action" && allowances.Actions < 1) ||
            (allowanceKind == "bonus" && allowances.BonusActions < 1) ||
            (allowanceKind == "reaction" && allowances.Reactions < 1))
        {
            return Fail(state, rng, $"No {allowanceKind} allowance remaining.");
        }

        var freeHands = InventoryRules.GetFreeHands(actor.Character.Inventory, content.Items);
        var hasFocus = InventoryRules.HasSpellFocusOrComponentPouch(actor.Character.Inventory, content.Items);
        var environment = new SpellCastEnvironment(InCombat: true, FreeHands: freeHands, HasSpellFocus: hasFocus, BonusActionSpellCastThisTurn: actor.CastBonusActionSpellThisTurn);
        SpellCastSource? source = action.SpellSource;
        if (source is null)
        {
            var options = SpellRules.GetCastOptions(actor.Character, content, spell.Id, environment);
            if (!options.CanCast)
            {
                return Fail(state, rng, options.Errors.FirstOrDefault() ?? "Cannot cast spell.");
            }

            source = options.Options.FirstOrDefault(o => spell.Level == 0 || o.Source.Kind == SpellCastSourceKind.SpellSlot)?.Source ?? options.Options[0].Source;
        }

        SpellCastResult cast;
        try
        {
            cast = SpellRules.CastSpell(actor.Character, content, spell.Id, source, environment);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(state, rng, ex.Message);
        }

        allowances = allowanceKind switch
        {
            "bonus" => allowances with { BonusActions = allowances.BonusActions - 1 },
            "reaction" => allowances with { Reactions = allowances.Reactions - 1 },
            _ => allowances with { Actions = allowances.Actions - 1 },
        };
        state = WithAllowances(state, actor.Id, allowances);
        var updatedActor = actor with
        {
            Character = cast.Character,
            CastBonusActionSpellThisTurn = actor.CastBonusActionSpellThisTurn || allowanceKind == "bonus",
        };
        state = ReplaceCombatant(state, updatedActor);
        var events = new List<CombatEvent> { new("spell_cast", actor.Id, action.TargetId, cast.EffectiveSlotLevel, spell.Id) };
        if (cast.StartedConcentration)
        {
            events.Add(new CombatEvent("concentration_started", actor.Id, null, null, spell.Id));
        }

        if (cast.EndedConcentrationSpellId is not null)
        {
            events.Add(new CombatEvent("concentration_ended", actor.Id, null, null, cast.EndedConcentrationSpellId));
        }

        foreach (var effect in cast.Effects)
        {
            switch (effect.Kind.ToLowerInvariant())
            {
                case "damage":
                    if (targetId is null || !state.Combatants.TryGetValue(targetId.Value, out var damageTarget))
                    {
                        return Fail(state, rng, "Damage spell requires a target.");
                    }

                    ResolveSpellDamage(updatedActor, damageTarget, spell, effect, content, ref state, events, ref rng);
                    break;
                case "healing":
                    if (targetId is null || !state.Combatants.TryGetValue(targetId.Value, out var healTarget))
                    {
                        return Fail(state, rng, "Healing spell requires a target.");
                    }

                    var heal = effect.Dice is { } healDice ? RollDice(ref rng, healDice) : 0;
                    state = ReplaceCombatant(state, HealCombatant(healTarget, heal));
                    events.Add(new CombatEvent("healed", actor.Id, healTarget.Id, heal));
                    break;
                case "condition":
                    if (targetId is null || !state.Combatants.TryGetValue(targetId.Value, out var conditionTarget) || string.IsNullOrWhiteSpace(effect.ConditionId))
                    {
                        return Fail(state, rng, "Condition spell requires a target and condition.");
                    }

                    state = ReplaceCombatant(state, ApplyCondition(conditionTarget, effect.ConditionId, actor.Id, GetSpellDurationRounds(spell), content));
                    events.Add(new CombatEvent("condition_applied", actor.Id, conditionTarget.Id, null, effect.ConditionId));
                    break;
                default:
                    events.Add(new CombatEvent("spell_effect", actor.Id, targetId, null, effect.Kind));
                    break;
            }
        }

        state = CheckCombatEnd(state);
        return new CombatResult(state, rng, true, null, events);
    }

    private static void ResolveSpellDamage(
        CombatantState actor,
        CombatantState target,
        SpellDefinition spell,
        ScaledSpellEffect effect,
        GameContent content,
        ref CombatState updatedState,
        List<CombatEvent> events,
        ref RngState rng)
    {
        if (effect.Dice is not { } dice)
        {
            return;
        }

        var resolution = spell.Mechanics?.Resolution;
        var damageType = effect.DamageType ?? DamageType.Force;
        var damage = 0;
        if (resolution?.Kind == SpellResolutionKind.SavingThrow && resolution.SaveAbility is { } saveAbility)
        {
            var dc = SpellRules.GetSpellSaveDC(actor.Character!, content);
            var save = RollSavingThrow(target, saveAbility, dc, content, rng);
            rng = save.Rng;
            events.Add(new CombatEvent("saving_throw", target.Id, null, save.Total, save.Success ? "success" : "failure"));
            if (!save.Success || resolution.HalfOnSuccess)
            {
                var rolled = RollDice(ref rng, dice);
                damage = save.Success ? rolled / 2 : rolled;
                updatedState = ApplyDamageToState(updatedState, target.Id, damage, damageType, content, out var taken);
                events.Add(new CombatEvent("damage", actor.Id, target.Id, taken, damageType.ToString()));
            }
        }
        else if (resolution?.Kind == SpellResolutionKind.AttackRoll)
        {
            var bonus = SpellRules.GetSpellAttackBonus(actor.Character!, content);
            var advantage = GetAttackAdvantage(actor, target, content);
            var (roll, afterRoll) = rng.RollD20(advantage, bonus);
            rng = afterRoll;
            var natural = roll.Rolls[0];
            var hit = natural != 1 && (natural == 20 || roll.Total >= target.ArmorClass);
            events.Add(new CombatEvent("spell_attack_roll", actor.Id, target.Id, roll.Total, hit ? (natural == 20 ? "critical" : "hit") : "miss"));
            if (hit)
            {
                var crit = natural == 20;
                var expression = crit ? dice with { Count = dice.Count * 2 } : dice;
                damage = RollDice(ref rng, expression);
                updatedState = ApplyDamageToState(updatedState, target.Id, damage, damageType, content, out var taken);
                events.Add(new CombatEvent("damage", actor.Id, target.Id, taken, damageType.ToString()));
            }
        }
        else
        {
            damage = RollDice(ref rng, dice);
            updatedState = ApplyDamageToState(updatedState, target.Id, damage, damageType, content, out var taken);
            events.Add(new CombatEvent("damage", actor.Id, target.Id, taken, damageType.ToString()));
        }

        updatedState = CheckConcentrationOnDamage(updatedState, target.Id, damage, content, ref rng, events);
    }

    private static CombatResult AdvanceTurn(CombatState state, GameContent content, RngState rng)
    {
        var events = new List<CombatEvent>();
        var order = state.InitiativeOrder;
        var index = state.CurrentTurnIndex;
        var round = state.Round;
        CombatState updated = state;
        for (var attempts = 0; attempts < order.Count + 1; attempts++)
        {
            index++;
            if (index >= order.Count)
            {
                index = 0;
                round++;
                updated = ExpireRoundEffects(updated);
                events.Add(new CombatEvent("round_started", null, null, round));
            }

            if (!updated.Combatants.TryGetValue(order[index], out var combatant))
            {
                continue;
            }

            var startActor = combatant with
            {
                IsDodging = false,
                IsDisengaged = false,
                HasHelpAdvantage = false,
                UsedCleaveThisTurn = false,
                UsedNickThisTurn = false,
                CastBonusActionSpellThisTurn = false,
            };
            updated = ClearMasteryDebuffsFromSource(updated, startActor.Id);
            if (!startActor.IsDead && startActor.Hp <= 0 && !startActor.IsStable && startActor.IsPlayerCharacter)
            {
                startActor = ResolveDeathSave(startActor, ref rng, events);
            }

            updated = ReplaceCombatant(updated, startActor);
            updated = CheckCombatEnd(updated);
            if (updated.Phase == CombatPhase.Ended)
            {
                return new CombatResult(updated with { CurrentTurnIndex = index, Round = round }, rng, true, null, events);
            }

            var speed = EffectiveSpeed(startActor, content);
            updated = WithAllowances(updated, startActor.Id, CombatantAllowances.ForTurn(speed));
            if (startActor.IsDead || startActor.IsStable || startActor.Hp <= 0 || IsIncapacitated(startActor, content))
            {
                continue;
            }

            updated = updated with { CurrentTurnIndex = index, Round = round };
            updated = CheckCombatEnd(updated);
            events.Add(new CombatEvent("turn_started", startActor.Id, null, updated.Round));
            return new CombatResult(updated, rng, true, null, events);
        }

        updated = CheckCombatEnd(updated with { CurrentTurnIndex = index, Round = round });
        return new CombatResult(updated, rng, true, null, events);
    }

    private static CombatantState ResolveDeathSave(CombatantState combatant, ref RngState rng, List<CombatEvent> events)
    {
        var (natural, next) = rng.NextDie(20);
        rng = next;
        var successes = combatant.DeathSaveSuccesses;
        var failures = combatant.DeathSaveFailures;
        var stable = combatant.IsStable;
        var dead = combatant.IsDead;
        var hp = combatant.Hp;
        if (natural == 20)
        {
            hp = 1;
            successes = 0;
            failures = 0;
        }
        else if (natural == 1)
        {
            failures += 2;
        }
        else if (natural >= 10)
        {
            successes++;
        }
        else
        {
            failures++;
        }

        if (failures >= 3)
        {
            dead = true;
        }
        else if (successes >= 3)
        {
            stable = true;
        }

        events.Add(new CombatEvent("death_save", combatant.Id, null, natural, $"{successes}/{failures}"));
        var updated = combatant with
        {
            Hp = hp,
            DeathSaveSuccesses = Math.Min(3, successes),
            DeathSaveFailures = Math.Min(3, failures),
            IsStable = stable,
            IsDead = dead,
        };
        if (hp > 0)
        {
            updated = RemoveCondition(updated, "unconscious");
            updated = RemoveCondition(updated, "prone");
        }

        return updated;
    }

    private static CombatState ApplyDamageToState(
        CombatState state,
        Guid targetId,
        int rawDamage,
        DamageType damageType,
        GameContent content,
        out int damageTaken)
    {
        damageTaken = 0;
        if (rawDamage <= 0 || !state.Combatants.TryGetValue(targetId, out var target))
        {
            return state;
        }

        if (target.Immunities.Contains(damageType))
        {
            return state;
        }

        var damage = target.Resistances.Contains(damageType) ? rawDamage / 2 : rawDamage;
        if (HasConditionMechanic(target, content, m => m.ResistanceToAllDamage))
        {
            damage /= 2;
        }

        damageTaken = damage;
        var tempAbsorb = Math.Min(target.TempHp, damage);
        var remaining = damage - tempAbsorb;
        var newHp = Math.Max(0, target.Hp - remaining);
        var updated = target with { TempHp = target.TempHp - tempAbsorb, Hp = newHp };
        if (newHp == 0 && !target.IsDead)
        {
            if (target.IsPlayerCharacter)
            {
                if (damage >= target.MaxHp)
                {
                    updated = updated with { IsDead = true };
                }
                else
                {
                    updated = ApplyCondition(updated, "unconscious", Guid.Empty, 0, content, persistent: true);
                    updated = ApplyCondition(updated, "prone", Guid.Empty, 0, content, persistent: true);
                }
            }
            else
            {
                updated = updated with { IsDead = true };
            }
        }

        updated = BreakConcentrationIfIncapacitatedOrDead(updated, content);
        return ReplaceCombatant(state, updated);
    }

    private static CombatantState HealCombatant(CombatantState target, int amount)
    {
        if (amount <= 0 || target.IsDead)
        {
            return target;
        }

        var newHp = Math.Min(target.MaxHp, target.Hp + amount);
        var updated = target with
        {
            Hp = newHp,
            DeathSaveSuccesses = 0,
            DeathSaveFailures = 0,
            IsStable = false,
        };
        if (newHp > 0)
        {
            updated = RemoveCondition(updated, "unconscious");
            updated = RemoveCondition(updated, "prone");
        }

        return updated;
    }

    private static CombatantState ApplyCondition(
        CombatantState target,
        string conditionId,
        Guid sourceId,
        int durationRounds,
        GameContent content,
        bool persistent = false)
    {
        if (target.IsDead || target.ConditionImmunities.Contains(conditionId, StringComparer.OrdinalIgnoreCase))
        {
            return target;
        }

        if (string.Equals(conditionId, "exhaustion", StringComparison.OrdinalIgnoreCase))
        {
            var updatedExhaustion = target with { Exhaustion = Math.Min(6, target.Exhaustion + 1) };
            if (updatedExhaustion.Exhaustion >= 6)
            {
                updatedExhaustion = updatedExhaustion with { IsDead = true };
                updatedExhaustion = BreakConcentrationIfIncapacitatedOrDead(updatedExhaustion, content);
            }

            return updatedExhaustion;
        }

        if (!content.Conditions.ContainsKey(conditionId))
        {
            return target;
        }

        if (target.ActiveEffects.Any(e => string.Equals(e.ConditionId, conditionId, StringComparison.OrdinalIgnoreCase)))
        {
            return target;
        }

        var duration = persistent
            ? new EffectDuration(Engine.Core.Domain.DurationType.UntilDispelled)
            : new EffectDuration(Engine.Core.Domain.DurationType.Rounds, Math.Max(1, durationRounds), DurationBoundary.EndOfTurn);
        var effect = new ActiveEffect
        {
            Id = conditionId,
            SourceId = sourceId == Guid.Empty ? "combat" : sourceId.ToString(),
            ConditionId = conditionId,
            Duration = duration,
            Stacking = EffectStacking.NoStack,
        };
        var updated = target with { ActiveEffects = ActiveEffectRules.Apply(target.ActiveEffects, effect) };
        return BreakConcentrationIfIncapacitatedOrDead(updated, content);
    }

    private static CombatantState RemoveCondition(CombatantState target, string conditionId)
    {
        if (!target.ActiveEffects.Any(e => string.Equals(e.ConditionId, conditionId, StringComparison.OrdinalIgnoreCase)))
        {
            return target;
        }

        return target with
        {
            ActiveEffects = target.ActiveEffects.Where(e => !string.Equals(e.ConditionId, conditionId, StringComparison.OrdinalIgnoreCase)).ToArray(),
        };
    }

    private static (bool Success, int Total, RngState Rng) RollSavingThrow(
        CombatantState target,
        Ability ability,
        int dc,
        GameContent content,
        RngState rng)
    {
        var mechanics = GetActiveConditionMechanics(target, content).ToList();
        if (mechanics.Any(m => m.AutoFailSaves?.Contains(ability) == true) || IsIncapacitated(target, content))
        {
            return (false, 0, rng);
        }

        var disadvantage = mechanics.Any(m => m.SaveDisadvantage?.Contains(ability) == true);
        var advantageStates = new List<AdvantageState> { disadvantage ? AdvantageState.Disadvantage : AdvantageState.Normal };
        if (target.Character is not null)
        {
            var effects = CharacterEffectRules.Derive(target.Character, content);
            var abilityKey = $"save:{ability.ToString().ToLowerInvariant()}";
            if (effects.HasAdvantage(abilityKey) || effects.HasAdvantage("save:all") || effects.HasAdvantage("all"))
            {
                advantageStates.Add(AdvantageState.Advantage);
            }

            if (effects.HasDisadvantage(abilityKey) || effects.HasDisadvantage("save:all") || effects.HasDisadvantage("all"))
            {
                advantageStates.Add(AdvantageState.Disadvantage);
            }
        }

        var bonus = target.SavingThrowBonuses.TryGetValue(ability, out var saveBonus)
            ? saveBonus
            : target.AbilityScores.Modifier(ability);
        bonus -= target.Exhaustion * 2;
        var (roll, next) = rng.RollD20(ModifierRules.AggregateAdvantage(advantageStates), bonus);
        return (roll.Total >= dc, roll.Total, next);
    }

    private static AdvantageState GetAttackAdvantage(CombatantState actor, CombatantState target, GameContent content)
    {
        var states = new List<AdvantageState>();
        foreach (var mechanics in GetActiveConditionMechanics(actor, content))
        {
            states.Add(mechanics.AttacksFrom);
        }

        foreach (var mechanics in GetActiveConditionMechanics(target, content))
        {
            states.Add(mechanics.AttacksAgainst);
        }

        if (target.IsDodging)
        {
            states.Add(AdvantageState.Disadvantage);
        }

        if (actor.HasHelpAdvantage)
        {
            states.Add(AdvantageState.Advantage);
        }

        if (actor.VexTargetId == target.Id)
        {
            states.Add(AdvantageState.Advantage);
        }

        if (actor.HasSapDisadvantage)
        {
            states.Add(AdvantageState.Disadvantage);
        }

        if (actor.Character is not null)
        {
            var effects = CharacterEffectRules.Derive(actor.Character, content);
            if (effects.HasAdvantage("attack") || effects.HasAdvantage("all"))
            {
                states.Add(AdvantageState.Advantage);
            }

            if (effects.HasDisadvantage("attack") || effects.HasDisadvantage("all"))
            {
                states.Add(AdvantageState.Disadvantage);
            }
        }

        return ModifierRules.AggregateAdvantage(states);
    }

    private static IEnumerable<ConditionMechanics> GetActiveConditionMechanics(CombatantState combatant, GameContent content)
    {
        foreach (var effect in combatant.ActiveEffects)
        {
            if (!string.IsNullOrWhiteSpace(effect.ConditionId) &&
                content.Conditions.TryGetValue(effect.ConditionId!, out var definition))
            {
                yield return definition.Mechanics;
            }
        }

        if (combatant.Exhaustion > 0 && content.Conditions.TryGetValue("exhaustion", out var exhaustion))
        {
            yield return exhaustion.Mechanics;
        }
    }

    private static bool HasConditionMechanic(CombatantState combatant, GameContent content, Func<ConditionMechanics, bool> predicate)
        => GetActiveConditionMechanics(combatant, content).Any(predicate);

    private static bool IsIncapacitated(CombatantState combatant, GameContent content)
        => combatant.Hp <= 0 || HasConditionMechanic(combatant, content, m => m.Incapacitated);

    private static CombatantState BreakConcentrationIfIncapacitatedOrDead(CombatantState target, GameContent content)
    {
        if (target.Character is null ||
            string.IsNullOrWhiteSpace(target.Character.Spellcasting.ActiveConcentrationSpellId))
        {
            return target;
        }

        if (!target.IsDead && !IsIncapacitated(target, content))
        {
            return target;
        }

        var (updatedCharacter, _) = SpellRules.EndConcentration(target.Character);
        return target with { Character = updatedCharacter };
    }

    private static bool IsSpeedZero(CombatantState combatant, GameContent content)
        => HasConditionMechanic(combatant, content, m => m.SpeedZero);

    private static bool IsParalyzedOrUnconscious(CombatantState combatant, GameContent content)
        => combatant.ActiveEffects.Any(e =>
            string.Equals(e.ConditionId, "paralyzed", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(e.ConditionId, "unconscious", StringComparison.OrdinalIgnoreCase));

    private static int EffectiveSpeed(CombatantState combatant, GameContent? content)
    {
        var speed = combatant.Speed - (combatant.Exhaustion * 5) - combatant.SlowPenaltyFeet;
        return Math.Max(0, speed);
    }

    private static int GetSpellDurationRounds(SpellDefinition spell)
    {
        var duration = spell.Duration;
        return duration.Type switch
        {
            Engine.Core.Content.DurationType.Round => Math.Max(1, duration.Value),
            Engine.Core.Content.DurationType.Minute => Math.Max(1, duration.Value * 10),
            _ => 10,
        };
    }

    private static int RollDice(ref RngState rng, DiceExpression expression)
    {
        var (roll, next) = rng.Roll(expression);
        rng = next;
        return roll.Total;
    }

    private static CombatState CheckConcentrationOnDamage(
        CombatState state,
        Guid targetId,
        int damage,
        GameContent content,
        ref RngState rng,
        List<CombatEvent> events)
    {
        if (damage <= 0 || !state.Combatants.TryGetValue(targetId, out var target) || target.Character is null)
        {
            return state;
        }

        if (string.IsNullOrWhiteSpace(target.Character.Spellcasting.ActiveConcentrationSpellId))
        {
            return state;
        }

        if (target.IsDead || IsIncapacitated(target, content))
        {
            var (endedCharacter, endedSpellId) = SpellRules.EndConcentration(target.Character);
            events.Add(new CombatEvent("concentration_ended", target.Id, null, null, endedSpellId));
            return ReplaceCombatant(state, target with { Character = endedCharacter });
        }

        var check = SpellRules.CheckConcentration(target.Character, content, damage, rng);
        rng = check.Rng;
        events.Add(new CombatEvent("concentration_check", target.Id, null, check.Total, check.Maintained ? "maintained" : "broken"));
        if (!check.Maintained)
        {
            state = ReplaceCombatant(state, target with { Character = check.Character });
        }

        return state;
    }

    private static CombatState ExpireRoundEffects(CombatState state)
    {
        var result = state;
        foreach (var combatant in state.Combatants.Values)
        {
            var changed = false;
            var effects = new List<ActiveEffect>();
            foreach (var effect in combatant.ActiveEffects)
            {
                if (effect.Duration.Type == Engine.Core.Domain.DurationType.Rounds)
                {
                    changed = true;
                    var remaining = effect.Duration.Value - 1;
                    if (remaining > 0)
                    {
                        effects.Add(effect with { Duration = effect.Duration with { Value = remaining } });
                    }
                }
                else
                {
                    effects.Add(effect);
                }
            }

            if (changed)
            {
                result = ReplaceCombatant(result, combatant with { ActiveEffects = effects });
            }
        }

        return result;
    }

    private static CombatState CheckCombatEnd(CombatState state)
    {
        if (state.Phase == CombatPhase.Ended)
        {
            return state;
        }

        var ableTeams = state.Combatants.Values
            .Where(c => !c.IsDead && !c.IsStable && (c.Hp > 0 || c.IsPlayerCharacter))
            .Select(c => c.Team)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return ableTeams.Length <= 1 ? state with { Phase = CombatPhase.Ended } : state;
    }

    private static ActionDefinition? ResolveMonsterAction(CombatantState actor, string actionName, GameContent content)
    {
        if (actor.MonsterId is null || !content.Monsters.TryGetValue(actor.MonsterId, out var monster))
        {
            return null;
        }

        return monster.Actions
            .Concat(monster.Reactions ?? Array.Empty<ActionDefinition>())
            .Concat(monster.LegendaryActions ?? Array.Empty<ActionDefinition>())
            .FirstOrDefault(a =>
                string.Equals(a.Id, actionName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a.Name, actionName, StringComparison.OrdinalIgnoreCase));
    }

    private static CombatState ReplaceCombatant(CombatState state, CombatantState combatant)
    {
        if (combatant.Character is not null)
        {
            var updatedCharacter = combatant.Character with
            {
                CurrentHp = combatant.Hp,
                MaxHp = combatant.MaxHp,
                TemporaryHp = combatant.TempHp,
                ActiveEffects = combatant.ActiveEffects,
                Exhaustion = combatant.Exhaustion,
                IsDead = combatant.IsDead,
            };
            combatant = combatant with { Character = updatedCharacter };
        }

        var combatants = new Dictionary<Guid, CombatantState>(state.Combatants)
        {
            [combatant.Id] = combatant,
        };
        return state with { Combatants = combatants };
    }

    private static CombatState WithAllowances(CombatState state, Guid combatantId, CombatantAllowances allowances)
    {
        var map = new Dictionary<Guid, CombatantAllowances>(state.Allowances)
        {
            [combatantId] = allowances,
        };
        return state with { Allowances = map };
    }

    private static CombatResult Fail(CombatState state, RngState rng, string error)
        => new(state, rng, false, error, Array.Empty<CombatEvent>());

    private static CombatState ClearMasteryDebuffsFromSource(CombatState state, Guid sourceId)
    {
        var changed = false;
        var updated = new Dictionary<Guid, CombatantState>(state.Combatants);
        foreach (var kvp in state.Combatants)
        {
            var c = kvp.Value;
            var clearSap = c.SapSourceId == sourceId;
            var clearSlow = c.SlowSourceId == sourceId;
            var expireVex = c.Id == sourceId && c.VexSetRound is { } setRound && state.Round > setRound + 1;
            if (clearSap || clearSlow || expireVex)
            {
                updated[kvp.Key] = c with
                {
                    HasSapDisadvantage = clearSap ? false : c.HasSapDisadvantage,
                    SapSourceId = clearSap ? null : c.SapSourceId,
                    SlowPenaltyFeet = clearSlow ? 0 : c.SlowPenaltyFeet,
                    SlowSourceId = clearSlow ? null : c.SlowSourceId,
                    VexTargetId = expireVex ? null : c.VexTargetId,
                    VexSetRound = expireVex ? null : c.VexSetRound,
                };
                changed = true;
            }
        }

        return changed ? state with { Combatants = updated } : state;
    }

    private static CombatState ApplyHitWeaponMastery(
        CombatState state,
        Guid actorId,
        Guid targetId,
        WeaponMasteryProperty mastery,
        ItemDefinition weaponDef,
        DiceExpression? weaponBaseDamage,
        DamageType weaponDamageType,
        int weaponAbilityMod,
        int totalDamage,
        int maxRangeFeet,
        CombatContext context,
        ref RngState rng,
        List<CombatEvent> events)
    {
        var content = context.Content;
        if (!state.Combatants.TryGetValue(actorId, out var actor) ||
            !state.Combatants.TryGetValue(targetId, out var target))
        {
            return state;
        }

        switch (mastery)
        {
            case WeaponMasteryProperty.Push:
                if (!target.IsDead && target.Size <= Size.Large)
                {
                    var dx = Math.Sign(target.Position.X - actor.Position.X);
                    var dy = Math.Sign(target.Position.Y - actor.Position.Y);
                    if (dx != 0 || dy != 0)
                    {
                        var pos = target.Position;
                        var pushedCells = 0;
                        for (var step = 0; step < 2; step++)
                        {
                            var next = new GridPosition(pos.X + dx, pos.Y + dy, pos.Z);
                            var blockedByScene = context.Scene is { } sc &&
                                (next.X < 0 || next.Y < 0 || next.X >= sc.Width || next.Y >= sc.Height ||
                                 ExplorationRules.IsBlockingTerrain(ExplorationRules.GetCellTerrain(sc, next.X, next.Y, next.Z)));
                            var occupied = state.Combatants.Values.Any(c =>
                                c.Id != target.Id && !c.IsDead && c.Hp > 0 && c.Position.X == next.X && c.Position.Y == next.Y && c.Position.Z == next.Z);
                            if (blockedByScene || occupied)
                            {
                                break;
                            }

                            pos = next;
                            pushedCells++;
                        }

                        if (pushedCells > 0)
                        {
                            state = ReplaceCombatant(state, target with { Position = pos });
                            events.Add(new CombatEvent("weapon_mastery", actorId, targetId, pushedCells * 5, $"Push: pushed {target.Name} {pushedCells * 5} ft"));
                        }
                    }
                }

                break;

            case WeaponMasteryProperty.Sap:
                if (!target.IsDead)
                {
                    state = ReplaceCombatant(state, target with { HasSapDisadvantage = true, SapSourceId = actorId });
                    events.Add(new CombatEvent("weapon_mastery", actorId, targetId, null, $"Sap: {target.Name} has Disadvantage on its next attack roll"));
                }

                break;

            case WeaponMasteryProperty.Slow:
                if (!target.IsDead && totalDamage > 0)
                {
                    state = ReplaceCombatant(state, target with { SlowPenaltyFeet = 10, SlowSourceId = actorId });
                    events.Add(new CombatEvent("weapon_mastery", actorId, targetId, 10, $"Slow: reduced {target.Name}'s Speed by 10 ft"));
                }

                break;

            case WeaponMasteryProperty.Topple:
                if (!target.IsDead && actor.Character is not null)
                {
                    var dc = 8 + weaponAbilityMod + ProficiencyBonus.ForLevel(actor.Character.Level);
                    var saveBonus = target.SavingThrowBonuses.TryGetValue(Ability.Constitution, out var b)
                        ? b
                        : target.AbilityScores.Modifier(Ability.Constitution);
                    var (saveRoll, afterSave) = rng.RollD20(AdvantageState.Normal, saveBonus);
                    rng = afterSave;
                    var failed = saveRoll.Total < dc;
                    events.Add(new CombatEvent("saving_throw", targetId, actorId, saveRoll.Total, failed ? "failure" : "success"));
                    if (failed)
                    {
                        var proneTarget = ApplyCondition(target, "prone", actorId, 10, content, persistent: true);
                        state = ReplaceCombatant(state, proneTarget);
                        events.Add(new CombatEvent("weapon_mastery", actorId, targetId, dc, $"Topple: {target.Name} failed Con save (DC {dc}) and fell Prone"));
                    }
                    else
                    {
                        events.Add(new CombatEvent("weapon_mastery", actorId, targetId, dc, $"Topple: {target.Name} succeeded Con save (DC {dc})"));
                    }
                }

                break;

            case WeaponMasteryProperty.Vex:
                if (totalDamage > 0 && !target.IsDead)
                {
                    state = ReplaceCombatant(state, actor with { VexTargetId = targetId, VexSetRound = state.Round });
                    events.Add(new CombatEvent("weapon_mastery", actorId, targetId, null, $"Vex: Advantage on next attack against {target.Name}"));
                }

                break;

            case WeaponMasteryProperty.Cleave:
                var category = weaponDef.Mechanics?.Weapon?.Category ?? string.Empty;
                if (!actor.UsedCleaveThisTurn &&
                    category.Contains("Melee", StringComparison.OrdinalIgnoreCase) &&
                    actor.Character is not null &&
                    weaponBaseDamage is { } cleaveDice)
                {
                    var secondTarget = state.Combatants.Values
                        .Where(c => c.Id != targetId &&
                                    !string.Equals(c.Team, actor.Team, StringComparison.OrdinalIgnoreCase) &&
                                    !c.IsDead &&
                                    c.Hp > 0 &&
                                    GridDistanceFeet(c.Position, target.Position) <= 5 &&
                                    GridDistanceFeet(c.Position, actor.Position) <= maxRangeFeet)
                        .OrderBy(c => c.Id)
                        .FirstOrDefault();
                    if (secondTarget is not null)
                    {
                        state = ReplaceCombatant(state, actor with { UsedCleaveThisTurn = true });
                        var cleaveBonus = ProficiencyBonus.ForLevel(actor.Character.Level) + weaponAbilityMod - (actor.Exhaustion * 2);
                        var (cleaveRoll, afterCleaveRoll) = rng.RollD20(GetAttackAdvantage(actor, secondTarget, content), cleaveBonus);
                        rng = afterCleaveRoll;
                        var nat = cleaveRoll.Rolls[0];
                        var cleaveHit = nat != 1 && (nat == 20 || cleaveRoll.Total >= secondTarget.ArmorClass);
                        events.Add(new CombatEvent("attack_roll", actorId, secondTarget.Id, cleaveRoll.Total, cleaveHit ? "hit" : "miss"));
                        if (cleaveHit)
                        {
                            // Cleave omits positive ability modifier on damage.
                            var cleaveExpr = new DiceExpression(
                                nat == 20 ? cleaveDice.Count * 2 : cleaveDice.Count,
                                cleaveDice.Sides,
                                Math.Min(0, weaponAbilityMod));
                            var (dmgRoll, afterDmg) = rng.Roll(cleaveExpr);
                            rng = afterDmg;
                            state = ApplyDamageToState(state, secondTarget.Id, Math.Max(0, dmgRoll.Total), weaponDamageType, content, out var cleaveTaken);
                            events.Add(new CombatEvent("damage", actorId, secondTarget.Id, cleaveTaken, weaponDamageType.ToString()));
                            events.Add(new CombatEvent("weapon_mastery", actorId, secondTarget.Id, cleaveTaken, $"Cleave: hit {secondTarget.Name} for {cleaveTaken} {weaponDamageType} damage"));
                            state = CheckConcentrationOnDamage(state, secondTarget.Id, cleaveTaken, content, ref rng, events);
                        }
                        else
                        {
                            events.Add(new CombatEvent("weapon_mastery", actorId, secondTarget.Id, null, $"Cleave: missed {secondTarget.Name}"));
                        }
                    }
                }

                break;

            case WeaponMasteryProperty.Nick:
                state = TryResolveNickExtraAttack(state, actorId, targetId, weaponDef, content, ref rng, events);
                break;
        }

        return state;
    }

    private static CombatState TryResolveNickExtraAttack(
        CombatState state,
        Guid actorId,
        Guid targetId,
        ItemDefinition mainWeapon,
        GameContent content,
        ref RngState rng,
        List<CombatEvent> events)
    {
        if (!state.Combatants.TryGetValue(actorId, out var actor) ||
            !state.Combatants.TryGetValue(targetId, out var target) ||
            actor.UsedNickThisTurn ||
            actor.Character is null ||
            target.IsDead ||
            target.Hp <= 0)
        {
            return state;
        }

        var mainProps = mainWeapon.Mechanics?.Weapon?.Properties ?? Array.Empty<WeaponProperty>();
        if (!mainProps.Contains(WeaponProperty.Light))
        {
            return state;
        }

        // Find a second Light weapon equipped in OffHand (or a second Light weapon carried).
        ItemDefinition? offhandWeapon = null;
        var offhandSlot = actor.Character.Inventory.Equipped.FirstOrDefault(e => e.Slot == EquipmentSlot.OffHand);
        if (offhandSlot is not null)
        {
            var entry = actor.Character.Inventory.Items.FirstOrDefault(i => string.Equals(i.InstanceId, offhandSlot.EntryId, StringComparison.Ordinal));
            if (entry is not null &&
                content.Items.TryGetValue(entry.ItemId, out var item) &&
                item.Mechanics?.Weapon?.Properties?.Contains(WeaponProperty.Light) == true)
            {
                offhandWeapon = item;
            }
        }

        if (offhandWeapon is null)
        {
            // Fall back to a second Light weapon in inventory (e.g., 2 Daggers or Shortsword + Dagger).
            var mainCount = actor.Character.Inventory.Items
                .Where(i => string.Equals(i.ItemId, mainWeapon.Id, StringComparison.OrdinalIgnoreCase))
                .Sum(i => i.Quantity);
            offhandWeapon = actor.Character.Inventory.Items
                .Select(i => content.Items.GetValueOrDefault(i.ItemId))
                .FirstOrDefault(i => i is not null &&
                                     i.Type == ItemType.Weapon &&
                                     i.Mechanics?.Weapon?.Properties?.Contains(WeaponProperty.Light) == true &&
                                     (!string.Equals(i.Id, mainWeapon.Id, StringComparison.OrdinalIgnoreCase) || mainCount >= 2));
        }

        if (offhandWeapon?.Mechanics?.Weapon?.Damage is not { } offDice)
        {
            return state;
        }

        state = ReplaceCombatant(state, actor with { UsedNickThisTurn = true });
        var offProps = offhandWeapon.Mechanics.Weapon.Properties ?? Array.Empty<WeaponProperty>();
        var str = actor.AbilityScores.Modifier(Ability.Strength);
        var dex = actor.AbilityScores.Modifier(Ability.Dexterity);
        var offMod = offProps.Contains(WeaponProperty.Finesse) ? Math.Max(str, dex) : str;
        var hasTwf = actor.Character.Progression.FeatIds.Contains("two-weapon-fighting", StringComparer.OrdinalIgnoreCase);
        var offBonus = ProficiencyBonus.ForLevel(actor.Character.Level) + offMod - (actor.Exhaustion * 2);
        var (nickRoll, afterNick) = rng.RollD20(GetAttackAdvantage(actor, target, content), offBonus);
        rng = afterNick;
        var nat = nickRoll.Rolls[0];
        var hit = nat != 1 && (nat == 20 || nickRoll.Total >= target.ArmorClass);
        events.Add(new CombatEvent("attack_roll", actorId, targetId, nickRoll.Total, hit ? "hit" : "miss"));
        if (hit)
        {
            var dmgMod = hasTwf ? offMod : Math.Min(0, offMod);
            var dmgExpr = new DiceExpression(nat == 20 ? offDice.Count * 2 : offDice.Count, offDice.Sides, dmgMod);
            var (dmgRoll, afterDmg) = rng.Roll(dmgExpr);
            rng = afterDmg;
            var dmgType = offhandWeapon.Mechanics.Weapon.DamageType ?? DamageType.Piercing;
            state = ApplyDamageToState(state, targetId, Math.Max(0, dmgRoll.Total), dmgType, content, out var taken);
            events.Add(new CombatEvent("damage", actorId, targetId, taken, dmgType.ToString()));
            events.Add(new CombatEvent("weapon_mastery", actorId, targetId, taken, $"Nick: extra {offhandWeapon.Name} attack hit for {taken} {dmgType} damage (no Bonus Action used)"));
            state = CheckConcentrationOnDamage(state, targetId, taken, content, ref rng, events);
        }
        else
        {
            events.Add(new CombatEvent("weapon_mastery", actorId, targetId, null, $"Nick: extra {offhandWeapon.Name} attack missed (no Bonus Action used)"));
        }

        return state;
    }

    private static string? ValidateSpellRange(SpellDefinition spell, CombatantState actor, CombatantState target)
    {
        var distanceFeet = GridDistanceFeet(actor.Position, target.Position);
        switch (spell.Range.Type)
        {
            case RangeType.Self:
                if (target.Id != actor.Id && !string.Equals(target.Team, actor.Team, StringComparison.OrdinalIgnoreCase))
                {
                    return "Spell can only target self or an ally.";
                }

                return null;
            case RangeType.Touch:
                return distanceFeet > 5
                    ? $"Spell target is out of range ({distanceFeet} ft > 5 ft)."
                    : null;
            case RangeType.Feet:
                if (spell.Range.Value > 0 && distanceFeet > spell.Range.Value)
                {
                    return $"Spell target is out of range ({distanceFeet} ft > {spell.Range.Value} ft).";
                }

                return null;
            case RangeType.Miles:
                var maxMilesFeet = spell.Range.Value * 5280;
                return spell.Range.Value > 0 && distanceFeet > maxMilesFeet
                    ? $"Spell target is out of range ({distanceFeet} ft > {spell.Range.Value} mi)."
                    : null;
            default:
                return null;
        }
    }

    private static int GridDistanceFeet(GridPosition a, GridPosition b)
        => ChebyshevDistance(a, b) * 5;

    private static int ChebyshevDistance(GridPosition a, GridPosition b)
        => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
}

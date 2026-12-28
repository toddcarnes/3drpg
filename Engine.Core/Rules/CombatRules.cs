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
public static partial class CombatRules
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
        var surprisedIds = new List<Guid>();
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
            if (isSurprised)
            {
                surprisedIds.Add(combatant.Id);
            }

            var dexModifier = character.AbilityScores.Modifier(Ability.Dexterity);
            var characterEffects = CharacterEffectRules.Derive(character, content);
            var initiativeProficiency = characterEffects.InitiativeProficiency
                ? ProficiencyBonus.ForLevel(character.Level)
                : 0;
            var initiativeAdvantage = new List<AdvantageState>();
            if (isSurprised)
            {
                initiativeAdvantage.Add(AdvantageState.Disadvantage);
            }

            if (characterEffects.HasAdvantage("initiative") || characterEffects.HasAdvantage("all"))
            {
                initiativeAdvantage.Add(AdvantageState.Advantage);
            }

            var (roll, nextRng) = rng.RollD20(
                initiativeAdvantage.Count == 0 ? AdvantageState.Normal : ModifierRules.AggregateAdvantage(initiativeAdvantage),
                dexModifier + initiativeProficiency + characterEffects.InitiativeBonus - (character.Exhaustion * 2));
            rng = nextRng;
            if (ClassFeatureRules.HasFeature(character, content, "perfect-focus-15"))
            {
                var focusState = ProgressionRules.GetFeatureResourceStates(character, content)
                    .FirstOrDefault(resource => string.Equals(resource.FeatureId, ClassFeatureRules.FocusResource, StringComparison.OrdinalIgnoreCase));
                if (focusState is not null && focusState.RemainingUses < 4)
                {
                    var restored = ClassFeatureRules.RestoreResource(combatant.Character ?? character, content, ClassFeatureRules.FocusResource, 4 - focusState.RemainingUses);
                    combatant = combatant with { Character = restored };
                }
            }

            if (ClassFeatureRules.HasFeature(character, content, "persistent-rage-15"))
            {
                var rageState = ProgressionRules.GetFeatureResourceStates(character, content)
                    .FirstOrDefault(resource => string.Equals(resource.FeatureId, ClassFeatureRules.RageResource, StringComparison.OrdinalIgnoreCase));
                if (rageState is not null && rageState.RemainingUses == 0)
                {
                    var restored = ClassFeatureRules.RestoreResource(combatant.Character ?? character, content, ClassFeatureRules.RageResource, 1);
                    combatant = combatant with { Character = restored };
                }
            }

            if (ClassFeatureRules.HasFeature(character, content, "superior-inspiration-18"))
            {
                var inspirationState = ProgressionRules.GetFeatureResourceStates(character, content)
                    .FirstOrDefault(resource => string.Equals(resource.FeatureId, ClassFeatureRules.BardicInspirationResource, StringComparison.OrdinalIgnoreCase));
                if (inspirationState is not null && inspirationState.RemainingUses < 2)
                {
                    var restored = ClassFeatureRules.RestoreResource(combatant.Character ?? character, content, ClassFeatureRules.BardicInspirationResource, 2 - inspirationState.RemainingUses);
                    combatant = combatant with { Character = restored };
                }
            }

            if (ClassFeatureRules.HasFeature(character, content, "archdruid-20"))
            {
                var shapeState = ProgressionRules.GetFeatureResourceStates(character, content)
                    .FirstOrDefault(resource => string.Equals(resource.FeatureId, ClassFeatureRules.WildShapeResource, StringComparison.OrdinalIgnoreCase));
                if (shapeState is not null && shapeState.RemainingUses == 0)
                {
                    var restored = ClassFeatureRules.RestoreResource(combatant.Character ?? character, content, ClassFeatureRules.WildShapeResource, 1);
                    combatant = combatant with { Character = restored };
                }
            }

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
            if (spawn.Surprised == true)
            {
                surprisedIds.Add(combatant.Id);
            }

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

        var orderedEntries = combatants.Values
            .Select(c => new { c.Id, c.Initiative, Dexterity = c.AbilityScores.Modifier(Ability.Dexterity), SecondTurn = false })
            .ToList();
        foreach (var thief in combatants.Values.Where(c =>
                     c.IsPlayerCharacter &&
                     c.Character is not null &&
                     ClassFeatureRules.HasFeature(c.Character, content, "thiefs-reflexes")))
        {
            orderedEntries.Add(new { thief.Id, Initiative = thief.Initiative - 10, Dexterity = thief.AbilityScores.Modifier(Ability.Dexterity), SecondTurn = true });
        }

        var ordered = orderedEntries
            .OrderByDescending(c => c.Initiative)
            .ThenByDescending(c => c.Dexterity)
            .ThenBy(c => c.Id)
            .ThenBy(c => c.SecondTurn)
            .Select(c => c.Id)
            .ToArray();
        var allowances = combatants.Keys.ToDictionary(id => id, _ => CombatantAllowances.None with { Reactions = 1 });
        var firstActor = combatants[ordered[0]];
        allowances[firstActor.Id] = CombatantAllowances.ForTurn(EffectiveSpeed(firstActor, content));
        var hidden = new Dictionary<Guid, HiddenCreatureState>();
        if (gameState.Exploration is not null)
        {
            foreach (var pair in gameState.Exploration.HiddenStates)
            {
                if (combatants.TryGetValue(pair.Key, out var hiddenCombatant))
                {
                    hidden[pair.Key] = pair.Value;
                    combatants[pair.Key] = StealthRules.ApplyHiddenEffect(hiddenCombatant);
                }
            }
        }

        var combat = new CombatState(Guid.NewGuid())
        {
            SceneId = gameState.CurrentSceneId,
            InitiativeOrder = ordered,
            CurrentTurnIndex = 0,
            Combatants = combatants,
            Allowances = allowances,
            Phase = CombatPhase.Active,
            HiddenCreatures = hidden,
            SurprisedCombatantIds = surprisedIds,
        };
        var activeScene = !string.IsNullOrWhiteSpace(gameState.CurrentSceneId) &&
            content.Scenes.TryGetValue(gameState.CurrentSceneId, out var startScene)
            ? startScene
            : null;
        combat = StealthRules.RefreshCombatHidden(combat, activeScene, content, gameState.Exploration);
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

        if (state.Phase == CombatPhase.AwaitingReaction)
        {
            return ResolveReactionResponse(state, action, context, rng);
        }

        if (action.Kind == CombatActionKind.ReactionResponse)
        {
            return Fail(state, rng, "No pending reaction window.");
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

            var advanced = AdvanceTurn(state, context.Content, rng);
            return advanced.Success && advanced.State.Phase == CombatPhase.Active
                ? OpenReadyWindowsAfterResolution(state, advanced, context)
                : advanced;
        }

        if (state.CurrentActorId != action.ActorId)
        {
            return Fail(state, rng, "It is not this combatant's turn.");
        }

        if (actor.IsDead || actor.Hp <= 0 || IsIncapacitated(actor, context.Content))
        {
            return Fail(state, rng, "Actor cannot take actions.");
        }

        var previousState = state;
        var result = action.Kind switch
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
            CombatActionKind.Hide => ResolveHide(state, actor, context, rng),
            CombatActionKind.Ready => ResolveReady(state, actor, action, context, rng),
            CombatActionKind.Search => ResolveSearch(state, actor, action, context, rng),
            CombatActionKind.Study => ResolveStudy(state, actor, action, context, rng),
            CombatActionKind.Utilize => ResolveUtilize(state, actor, action, context, rng),
            CombatActionKind.UseOption => ResolveUseOption(state, actor, action, context, rng),
            CombatActionKind.UseFeature => ResolveUseFeature(state, actor, action, context, rng),
            CombatActionKind.Flee => ResolveFlee(state, actor, rng),
            CombatActionKind.OffhandAttack => ResolveAttack(state, actor, action, context, rng, offhandAttack: true),
            _ => Fail(state, rng, "Unsupported combat action."),
        };
        result = FinalizeVisibilityAfterAction(result, action, actor, context);
        return result.Success && result.State.Phase == CombatPhase.Active && result.State.PendingReactions.Count == 0
            ? OpenReadyWindowsAfterResolution(previousState, result, context)
            : result;
    }

    private static CombatResult FinalizeVisibilityAfterAction(
        CombatResult result,
        CombatAction action,
        CombatantState actor,
        CombatContext context)
    {
        if (!result.Success)
        {
            return result;
        }

        var state = result.State;
        var events = result.Events?.ToList() ?? new List<CombatEvent>();
        var preserveHiddenWithSupremeSneak = false;
        if (action.Kind == CombatActionKind.Attack &&
            context.Scene is not null &&
            state.Combatants.TryGetValue(actor.Id, out var liveActor) &&
            ClassFeatureRules.HasFeatureEffect(liveActor.ActiveEffects, "supreme-sneak"))
        {
            preserveHiddenWithSupremeSneak = StealthRules.HasAdjacentCover(
                context.Scene,
                context.Exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>(),
                liveActor.Position);
        }

        var endsHidden = !preserveHiddenWithSupremeSneak &&
            (action.Kind == CombatActionKind.Attack ||
             (action.Kind == CombatActionKind.CastSpell &&
              !string.IsNullOrWhiteSpace(action.SpellId) &&
              context.Content.Spells.TryGetValue(action.SpellId, out var spell) &&
              spell.Components.Verbal));
        if (endsHidden && state.HiddenStates.ContainsKey(actor.Id))
        {
            state = StealthRules.ClearCombatHidden(state, actor.Id);
            events.Add(new CombatEvent("hidden_ended", actor.Id, null, null, action.Kind == CombatActionKind.Attack ? "attack" : "verbal-spell"));
        }

        state = StealthRules.RefreshCombatHidden(state, context.Scene, context.Content, context.Exploration);
        return result with { State = state, Events = events };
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
        if (effects.HasPassiveFeature("aura-of-protection-6"))
        {
            var auraBonus = character.AbilityScores.Modifier(Ability.Charisma);
            foreach (var ability in Enum.GetValues<Ability>())
            {
                savingBonuses[ability] += auraBonus;
            }
        }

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
            Hp = Math.Min(character.CurrentHp, sheet.MaxHp),
            MaxHp = sheet.MaxHp,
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

    private static bool IsAmmunitionWeapon(ItemDefinition definition)
    {
        var weapon = definition.Mechanics?.Weapon;
        if (weapon is null)
        {
            return false;
        }

        return weapon.Properties?.Contains(WeaponProperty.Ammunition) == true ||
               definition.Properties?.WeaponProperties?.Contains(WeaponProperty.Ammunition) == true ||
               !string.IsNullOrWhiteSpace(weapon.AmmunitionType);
    }

    private static bool IsMatchingAmmunition(ItemDefinition definition, string? ammunitionType)
    {
        if (definition.Type != ItemType.Ammunition)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(ammunitionType))
        {
            return true;
        }

        var prefix = ammunitionType.Trim().ToLowerInvariant().TrimEnd('s');
        return definition.Id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
               definition.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static InventoryState? ConsumeAmmunition(InventoryState inventory, IReadOnlyDictionary<string, ItemDefinition> items, string? ammunitionType)
    {
        var consumed = false;
        var updated = ConsumeAmmunitionEntries(inventory.Items, items, ammunitionType, ref consumed);
        return consumed ? inventory with { Items = updated } : null;
    }

    private static IReadOnlyList<ItemEntry> ConsumeAmmunitionEntries(
        IReadOnlyList<ItemEntry> entries,
        IReadOnlyDictionary<string, ItemDefinition> items,
        string? ammunitionType,
        ref bool consumed)
    {
        var result = new List<ItemEntry>(entries.Count);
        foreach (var entry in entries)
        {
            if (!consumed &&
                items.TryGetValue(entry.ItemId, out var definition) &&
                IsMatchingAmmunition(definition, ammunitionType) &&
                entry.Quantity > 0)
            {
                consumed = true;
                if (entry.Quantity > 1)
                {
                    result.Add(entry with { Quantity = entry.Quantity - 1 });
                }

                continue;
            }

            if (!consumed && entry.Contents is { Count: > 0 })
            {
                var nested = ConsumeAmmunitionEntries(entry.Contents, items, ammunitionType, ref consumed);
                result.Add(consumed ? entry with { Contents = nested } : entry);
                continue;
            }

            result.Add(entry);
        }

        return result;
    }

    private static bool IsSneakAttackEligible(CombatState state, CombatantState actor, CombatantState target, GameContent content)
    {
        if (actor.Character is null)
        {
            return false;
        }

        var advantage = GetAttackAdvantage(actor, target, content);
        if (advantage == AdvantageState.Advantage)
        {
            return true;
        }

        if (advantage == AdvantageState.Disadvantage)
        {
            return false;
        }

        return state.Combatants.Values.Any(other =>
            other.Id != actor.Id &&
            other.Id != target.Id &&
            !other.IsDead &&
            other.Hp > 0 &&
            string.Equals(other.Team, actor.Team, StringComparison.OrdinalIgnoreCase) &&
            ChebyshevDistance(other.Position, target.Position) <= 1);
    }

    private static CombatResult ResolveAttack(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng,
        bool consumeAction = true,
        bool meleeOnly = false,
        bool freeAttack = false,
        bool isOpportunityAttack = false,
        bool offhandAttack = false)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances))
        {
            return Fail(state, rng, consumeAction ? "No Action remaining." : "No Reaction remaining.");
        }

        if (!freeAttack)
        {
            if (offhandAttack && allowances.BonusActions < 1)
            {
                return Fail(state, rng, "No Bonus Action remaining.");
            }

            if (offhandAttack && actor.UsedTurnOptions.Contains("offhand-attack", StringComparer.OrdinalIgnoreCase))
            {
                return Fail(state, rng, "Off-hand attack already used this turn.");
            }

            if (!offhandAttack && consumeAction && allowances.Actions < 1 && actor.ExtraAttacksRemaining < 1)
            {
                return Fail(state, rng, "No Action remaining.");
            }

            if (!consumeAction && allowances.Reactions < 1)
            {
                return Fail(state, rng, "No Reaction remaining.");
            }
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

        var actionName = action.ActionName;
        if (meleeOnly && string.IsNullOrWhiteSpace(actionName) && actor.MonsterId is not null &&
            content.Monsters.TryGetValue(actor.MonsterId, out var monsterForMelee))
        {
            var meleeAction = monsterForMelee.Actions.FirstOrDefault(a =>
                a.Mechanics?.AttackBonus is not null && a.Mechanics.RangeNormalFeet is null)
                ?? monsterForMelee.Actions.FirstOrDefault(a => a.Mechanics?.AttackBonus is not null);
            actionName = meleeAction?.Id;
        }

        if (!string.IsNullOrWhiteSpace(actionName))
        {
            var monsterAction = ResolveMonsterAction(actor, actionName, content);
            if (monsterAction?.Mechanics is null)
            {
                return Fail(state, rng, $"Unknown or unstructured monster action '{actionName}'.");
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
        var isPactWeapon = false;
        var isPactWeaponAttack = false;
        var actorEffects = actor.Character is not null
            ? CharacterEffectRules.Derive(actor.Character, content)
            : null;

        if (actor.Character is not null && attackBonus is null && saveDc is null && damageParts.Count == 0)
        {
            var weapon = InventoryRules.GetEquippedWeapon(
                actor.Character.Inventory,
                content.Items,
                offhandAttack ? EquipmentSlot.OffHand : EquipmentSlot.MainHand);
            if (meleeOnly && weapon is not null &&
                (weapon.Definition.Mechanics?.Weapon?.Category?.Contains("Ranged", StringComparison.OrdinalIgnoreCase) == true))
            {
                weapon = null;
            }

            if (offhandAttack)
            {
                var mainWeapon = InventoryRules.GetEquippedWeapon(actor.Character.Inventory, content.Items, EquipmentSlot.MainHand);
                var offProps = weapon?.Definition.Mechanics?.Weapon?.Properties ?? Array.Empty<WeaponProperty>();
                var mainProps = mainWeapon?.Definition.Mechanics?.Weapon?.Properties ?? Array.Empty<WeaponProperty>();
                if (weapon is null ||
                    mainWeapon is null ||
                    !offProps.Contains(WeaponProperty.Light) ||
                    !mainProps.Contains(WeaponProperty.Light) ||
                    string.Equals(weapon.Entry.InstanceId, mainWeapon.Entry.InstanceId, StringComparison.Ordinal))
                {
                    return Fail(state, rng, "Off-hand attack requires two different equipped Light weapons.");
                }
            }

            if (weapon is not null)
            {
                activeWeaponDef = weapon.Definition;
                weaponBaseDamage = weapon.Damage;
                weaponDamageType = weapon.DamageType;
                isPactWeapon = string.Equals(actor.Character.OptionState.PactWeaponItemId, weapon.Definition.Id, StringComparison.OrdinalIgnoreCase) &&
                               actorEffects?.PactWeaponCharismaSubstitution == true;
                isPactWeaponAttack = isPactWeapon && actorEffects is not null &&
                                     (actorEffects.PactWeaponCharismaSubstitution ||
                                      actorEffects.PactWeaponProficiency ||
                                      actorEffects.PactWeaponExtraAttacks > 0 ||
                                      actorEffects.PactWeaponDamageTypes.Count > 0);
                var requestedPactDamageType = action.OptionDamageType;
                if (isPactWeapon &&
                    !string.IsNullOrWhiteSpace(requestedPactDamageType) &&
                    actorEffects?.PactWeaponDamageTypes.Contains(requestedPactDamageType!) == true &&
                    Enum.TryParse<DamageType>(requestedPactDamageType, ignoreCase: true, out var requestedDamage))
                {
                    weaponDamageType = requestedDamage;
                }
                else if (isPactWeapon &&
                         !string.IsNullOrWhiteSpace(actor.Character.OptionState.PactWeaponDamageType) &&
                         Enum.TryParse<DamageType>(actor.Character.OptionState.PactWeaponDamageType, ignoreCase: true, out var storedDamage))
                {
                    weaponDamageType = storedDamage;
                }

                damageParts.Add(new CombatDamagePart(weapon.Damage.ToString(), weaponDamageType));
                var strength = actor.AbilityScores.Modifier(Ability.Strength);
                var dexterity = actor.AbilityScores.Modifier(Ability.Dexterity);
                var weaponProps = weapon.Definition.Mechanics?.Weapon?.Properties ?? Array.Empty<WeaponProperty>();
                var category = weapon.Definition.Mechanics?.Weapon?.Category ?? string.Empty;
                var abilityMod = isPactWeapon
                    ? actor.AbilityScores.Modifier(Ability.Charisma)
                    : weaponProps.Contains(WeaponProperty.Finesse)
                        ? Math.Max(strength, dexterity)
                        : category.Contains("Ranged", StringComparison.OrdinalIgnoreCase) ? dexterity : strength;
                weaponAbilityMod = abilityMod;
                if (offhandAttack)
                {
                    var hasTwf = actorEffects?.LightWeaponBonusAttackAbilityDamage == true ||
                                 actor.Character.Progression.FeatIds.Contains("two-weapon-fighting", StringComparer.OrdinalIgnoreCase);
                    var offhandMod = hasTwf ? abilityMod : Math.Min(0, abilityMod);
                    damageParts.Clear();
                    damageParts.Add(new CombatDamagePart(
                        new DiceExpression(weapon.Damage.Count, weapon.Damage.Sides, offhandMod).ToString(),
                        weaponDamageType));
                }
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

        if (action.OnHitOptions is { Count: > 0 } requestedOnHit)
        {
            var onHitError = ValidateOnHitOptions(actor, requestedOnHit, isPactWeaponAttack, content);
            if (onHitError is not null)
            {
                return Fail(state, rng, onHitError);
            }
        }

        if (!freeAttack &&
            activeWeaponDef is not null &&
            actor.Character is not null &&
            IsAmmunitionWeapon(activeWeaponDef))
        {
            var ammoType = activeWeaponDef.Mechanics?.Weapon?.AmmunitionType;
            if (InventoryRules.CountAmmunition(actor.Character.Inventory, content.Items, ammoType) <= 0)
            {
                return Fail(state, rng, $"No matching ammunition ({ammoType ?? "ammunition"}) available.");
            }

            var consumedInventory = ConsumeAmmunition(actor.Character.Inventory, content.Items, ammoType);
            if (consumedInventory is null)
            {
                return Fail(state, rng, $"No matching ammunition ({ammoType ?? "ammunition"}) available.");
            }

            actor = actor with { Character = actor.Character with { Inventory = consumedInventory } };
            state = ReplaceCombatant(state, actor);
        }

        if (!freeAttack)
        {
            if (consumeAction)
            {
                if (offhandAttack)
                {
                    allowances = allowances with { BonusActions = allowances.BonusActions - 1 };
                    state = WithAllowances(state, actor.Id, allowances);
                    actor = MarkTurnOption(actor, "offhand-attack");
                    state = ReplaceCombatant(state, actor);
                }
                else
                {
                    var usingExtraAttack = isPactWeaponAttack && actor.ExtraAttacksRemaining > 0 && allowances.Actions < 1;
                    if (usingExtraAttack)
                    {
                        actor = actor with { ExtraAttacksRemaining = actor.ExtraAttacksRemaining - 1 };
                        state = ReplaceCombatant(state, actor);
                    }
                    else
                    {
                        if (allowances.Actions < 1)
                        {
                            return Fail(state, rng, "No Action remaining.");
                        }

                        allowances = allowances with { Actions = allowances.Actions - 1 };
                        state = WithAllowances(state, actor.Id, allowances);
                        if (isPactWeaponAttack && actorEffects?.PactWeaponExtraAttacks > 0 && actor.ExtraAttacksRemaining == 0)
                        {
                            actor = actor with { ExtraAttacksRemaining = actorEffects.PactWeaponExtraAttacks };
                            state = ReplaceCombatant(state, actor);
                        }
                    }
                }
            }
            else
            {
                allowances = allowances with { Reactions = allowances.Reactions - 1 };
                state = WithAllowances(state, actor.Id, allowances);
            }
        }

        if (saveDc is { } dc && saveAbility is { } ability)
        {
            return ResolveSavingThrowAction(state, actor, target, ability, dc, halfOnSuccess, damageParts, conditions, action.DurationRounds, context, rng);
        }

        var advantage = GetAttackAdvantage(actor, target, content, isOpportunityAttack);
        var effectiveBonus = (attackBonus ?? 0) - (actor.Exhaustion * 2);
        effectiveBonus += GetActiveEffectRollBonus(actor.ActiveEffects);
        if (actor.Character is not null && ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "sacred-weapon"))
        {
            effectiveBonus += actor.AbilityScores.Modifier(Ability.Charisma);
        }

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
        var consumedSteadyAim = ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "steady-aim-3");
        var consumedStrokeOfLuck = ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "stroke-of-luck-20");
        var remainingEffects = actor.ActiveEffects
            .Where(effect =>
                !(consumedSteadyAim && string.Equals(effect.Id, ClassFeatureRules.FeatureEffectId("steady-aim-3"), StringComparison.OrdinalIgnoreCase)) &&
                !(consumedStrokeOfLuck && string.Equals(effect.Id, ClassFeatureRules.FeatureEffectId("stroke-of-luck-20"), StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        var updatedActor = actor with
        {
            HasHelpAdvantage = false,
            HasSapDisadvantage = false,
            SapSourceId = null,
            VexTargetId = consumedVex ? null : actor.VexTargetId,
            VexSetRound = consumedVex ? null : actor.VexSetRound,
            ActiveEffects = remainingEffects,
            AttackedThisTurn = actor.AttackedThisTurn.Contains(target.Id)
                ? actor.AttackedThisTurn
                : actor.AttackedThisTurn.Append(target.Id).ToArray(),
        };
        if (updatedActor.Character is not null)
        {
            updatedActor = updatedActor with { Character = updatedActor.Character with { ActiveEffects = remainingEffects } };
        }

        var (roll, nextRng) = rng.RollD20(advantage, effectiveBonus);
        var natural = roll.Rolls[0];
        if (consumedStrokeOfLuck)
        {
            natural = 20;
            roll = roll with { Rolls = new[] { 20 }, Total = 20 + effectiveBonus };
        }

        var critThreshold = GetCriticalThreshold(actor, content);
        var isCrit = natural >= critThreshold || (IsParalyzedOrUnconscious(target, content) && distanceFeet <= 5);
        var isHit = natural != 1 && (natural >= critThreshold || natural == 20 || roll.Total >= target.ArmorClass);
        var events = new List<CombatEvent>
        {
            new("attack_roll", actor.Id, target.Id, roll.Total, isHit ? (isCrit ? "critical" : "hit") : "miss"),
        };
        if (consumedStrokeOfLuck)
        {
            events.Add(new CombatEvent("feature_activated", actor.Id, target.Id, 20, "Stroke of Luck"));
        }

        state = ReplaceCombatant(state, updatedActor);
        actor = updatedActor;
        var currentRng = nextRng;
        if (!isHit)
        {
            if (activeMastery == WeaponMasteryProperty.Graze && weaponAbilityMod > 0)
            {
                state = ApplyDamageToState(state, target.Id, weaponAbilityMod, weaponDamageType, content, out var grazeDamage, events);
                events.Add(new CombatEvent("damage", actor.Id, target.Id, grazeDamage, weaponDamageType.ToString()));
                events.Add(new CombatEvent("weapon_mastery", actor.Id, target.Id, grazeDamage, $"Graze: dealt {grazeDamage} {weaponDamageType} damage on miss"));
                state = CheckConcentrationOnDamage(state, target.Id, grazeDamage, content, ref currentRng, events);
            }

            if (actor.Character is not null && ClassFeatureRules.HasFeature(actor.Character, content, "studied-attacks-13"))
            {
                var studied = state.Combatants[actor.Id];
                var studiedEffect = ClassFeatureRules.CreateFeatureEffect("studied-attacks-13", actor.Id, 2, target.Id.ToString());
                state = ReplaceCombatant(state, studied with { ActiveEffects = ActiveEffectRules.Apply(studied.ActiveEffects, studiedEffect) });
            }

            if (activeMastery == WeaponMasteryProperty.Nick && activeWeaponDef is not null)
            {
                state = TryResolveNickExtraAttack(state, actor.Id, target.Id, activeWeaponDef, content, ref currentRng, events);
            }

            if (consumeAction && !freeAttack && !isOpportunityAttack && activeWeaponDef is not null)
            {
                state = TryResolveHordeBreaker(state, actor.Id, target.Id, maxRange, context, ref currentRng, events);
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

        if (actor.Character is not null &&
            ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "rage-1") &&
            (activeWeaponDef is not null || actor.MonsterId is null))
        {
            flatDamageBonus += ClassFeatureRules.GetRageDamageBonus(actor.Character);
        }

        if (actorEffects?.HasPassiveFeature("empowered-strikes-6") == true &&
            activeWeaponDef is null &&
            string.Equals(action.OptionDamageType, "force", StringComparison.OrdinalIgnoreCase))
        {
            damageParts = damageParts.Select(part => part with { DamageType = DamageType.Force }).ToList();
        }

        var appliedFlatBonus = false;
        var minimumWeaponDie = GetWeaponDamageDieMinimum(actorEffects, activeWeaponDef, actor, offhandAttack);
        var savageAttackerUsed = false;
        var isFirstPart = true;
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

            int partDamage;
            if (isFirstPart &&
                activeWeaponDef is not null &&
                actorEffects?.WeaponDamageReroll == true &&
                !savageAttackerUsed &&
                !actor.UsedTurnOptions.Contains("savage-attacker", StringComparer.OrdinalIgnoreCase))
            {
                // Savage Attacker: once per turn, roll weapon damage dice twice and use the better total.
                var first = RollDamageExpression(ref currentRng, expression, minimumWeaponDie);
                var second = RollDamageExpression(ref currentRng, expression, minimumWeaponDie);
                partDamage = Math.Max(first, second);
                savageAttackerUsed = true;
                events.Add(new CombatEvent("feat", actor.Id, target.Id, partDamage, "savage-attacker"));
            }
            else
            {
                partDamage = RollDamageExpression(ref currentRng, expression, isFirstPart ? minimumWeaponDie : null);
            }

            isFirstPart = false;
            if (!appliedFlatBonus && flatDamageBonus != 0)
            {
                partDamage = Math.Max(0, partDamage + flatDamageBonus);
                appliedFlatBonus = true;
            }

            state = ApplyDamageToState(state, target.Id, partDamage, part.DamageType, content, out var damageTaken, events);
            totalDamage += damageTaken;
            events.Add(new CombatEvent("damage", actor.Id, target.Id, damageTaken, part.DamageType.ToString()));
        }

        if (savageAttackerUsed && state.Combatants.TryGetValue(actor.Id, out var savageActor))
        {
            actor = MarkTurnOption(savageActor, "savage-attacker");
            state = ReplaceCombatant(state, actor);
        }

        if (actorEffects is not null)
        {
            state = ApplyWeaponHitBonuses(
                state,
                actor.Id,
                target.Id,
                action,
                isPactWeaponAttack,
                isCrit,
                actorEffects,
                weaponDamageType,
                content,
                ref currentRng,
                events,
                ref totalDamage);
        }

        if (actor.Character is not null &&
            ClassFeatureRules.HasFeature(actor.Character, content, "frenzy") &&
            ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "rage-1") &&
            ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "reckless-attack-2") &&
            !actor.UsedTurnOptions.Contains("frenzy", StringComparer.OrdinalIgnoreCase))
        {
            var (frenzyRoll, frenzyRng) = currentRng.Roll(new DiceExpression(1, 6, 0));
            currentRng = frenzyRng;
            state = ApplyDamageToState(state, target.Id, frenzyRoll.Total, weaponDamageType, content, out var frenzyTaken, events);
            totalDamage += frenzyTaken;
            events.Add(new CombatEvent("feature_damage", actor.Id, target.Id, frenzyTaken, "Frenzy"));
            if (state.Combatants.TryGetValue(actor.Id, out var frenzyActor))
            {
                state = ReplaceCombatant(state, MarkTurnOption(frenzyActor, "frenzy"));
            }
        }

        if (action.OnHitOptions is { Count: > 0 } onHitOptions)
        {
            state = ApplyOnHitOptions(
                state,
                actor.Id,
                target.Id,
                onHitOptions,
                action,
                isPactWeaponAttack,
                isCrit,
                content,
                ref currentRng,
                events,
                ref totalDamage);
            state = ApplyFeatureOnHitOptions(
                state,
                actor.Id,
                target.Id,
                onHitOptions,
                action,
                isCrit,
                context,
                ref currentRng,
                events,
                ref totalDamage);
        }

        if (state.Combatants.TryGetValue(actor.Id, out var markedActor) &&
            ClassFeatureRules.HasFeatureEffect(markedActor.ActiveEffects, "favored-enemy-1", target.Id.ToString()))
        {
            var (hunterRoll, hunterRng) = currentRng.Roll(new DiceExpression(1, 6, 0));
            currentRng = hunterRng;
            state = ApplyDamageToState(state, target.Id, hunterRoll.Total, DamageType.Force, content, out var hunterTaken, events);
            totalDamage += hunterTaken;
            events.Add(new CombatEvent("feature_damage", actor.Id, target.Id, hunterTaken, "Hunter's Mark"));
        }

        if (state.Combatants.TryGetValue(target.Id, out var liveTarget) && liveTarget.Character is not null)
        {
            var targetEffects = CharacterEffectRules.Derive(liveTarget.Character, content);
            if (targetEffects.MultiattackDefense && !liveTarget.IsDead && liveTarget.Hp > 0)
            {
                state = ReplaceCombatant(state, liveTarget with { MultiattackDefenseSourceId = actor.Id });
            }
        }

        foreach (var condition in conditions)
        {
            if (state.Combatants.TryGetValue(target.Id, out var conditionedTarget))
            {
                var withCondition = ApplyCondition(conditionedTarget, condition, actor.Id, action.DurationRounds ?? 10, content);
                state = ReplaceCombatant(state, withCondition);
            }
        }

        if (state.Combatants.TryGetValue(target.Id, out var defeatedTarget) &&
            (defeatedTarget.IsDead || defeatedTarget.Hp <= 0) &&
            state.Combatants.TryGetValue(actor.Id, out var victoriousActor) &&
            victoriousActor.Character is not null &&
            ClassFeatureRules.HasFeature(victoriousActor.Character, content, "dark-ones-blessing"))
        {
            var blessingAmount = Math.Max(1, victoriousActor.AbilityScores.Modifier(Ability.Charisma) + ClassFeatureRules.GetClassLevel(victoriousActor.Character, "warlock"));
            var oldTemp = victoriousActor.TempHp;
            var newTemp = Math.Max(oldTemp, blessingAmount);
            victoriousActor = victoriousActor with { TempHp = newTemp };
            state = ReplaceCombatant(state, victoriousActor);
            events.Add(new CombatEvent("temp_hp", actor.Id, actor.Id, newTemp - oldTemp, "Dark One's Blessing"));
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

        if (consumeAction && !freeAttack && !isOpportunityAttack && activeWeaponDef is not null)
        {
            state = TryResolveHordeBreaker(state, actor.Id, target.Id, maxRange, context, ref currentRng, events);
        }

        state = CheckCombatEnd(state);
        return new CombatResult(state, currentRng, true, null, events);
    }

    private static string? ValidateOnHitOptions(
        CombatantState actor,
        IReadOnlyList<string> optionIds,
        bool isPactWeaponAttack,
        GameContent content)
    {
        if (actor.Character is null)
        {
            return "On-hit options require a player character.";
        }

        var featureError = ValidateFeatureOnHitOptions(actor, optionIds, content);
        if (featureError is not null)
        {
            return featureError;
        }

        foreach (var optionId in optionIds)
        {
            if (ClassFeatureRules.HasOnHitRuntime(optionId) || IsCunningStrikeRider(optionId))
            {
                continue;
            }

            if (!isPactWeaponAttack)
            {
                return $"Option '{optionId}' requires a hit with your pact weapon.";
            }

            var chosen = OptionMechanicsRules.FindChosenOption(actor.Character, content, optionId);
            if (chosen?.Mechanics is null)
            {
                return $"Option '{optionId}' is not available.";
            }

            if (actor.UsedTurnOptions.Contains(optionId, StringComparer.OrdinalIgnoreCase))
            {
                return $"Option '{optionId}' was already used this turn.";
            }

            if (string.Equals(chosen.Mechanics.Resource, OptionMechanicsRules.PactSlotResource, StringComparison.OrdinalIgnoreCase))
            {
                if (OptionMechanicsRules.FindLowestRemainingSpellSlotLevel(actor.Character) is null)
                {
                    return $"Option '{optionId}' requires an available Pact Magic spell slot.";
                }
            }
            else if (string.Equals(chosen.Mechanics.Resource, OptionMechanicsRules.HitDieResource, StringComparison.OrdinalIgnoreCase))
            {
                if (!OptionMechanicsRules.HasAvailableHitDie(actor.Character, content))
                {
                    return $"Option '{optionId}' requires an available Hit Die.";
                }
            }
        }

        return null;
    }

    private static CombatState ApplyOnHitOptions(
        CombatState state,
        Guid actorId,
        Guid targetId,
        IReadOnlyList<string> optionIds,
        CombatAction action,
        bool isPactWeaponAttack,
        bool isCrit,
        GameContent content,
        ref RngState rng,
        List<CombatEvent> events,
        ref int totalDamage)
    {
        if (!isPactWeaponAttack)
        {
            return state;
        }

        foreach (var optionId in optionIds)
        {
            if (!state.Combatants.TryGetValue(actorId, out var actor) || actor.Character is null)
            {
                break;
            }

            var chosen = OptionMechanicsRules.FindChosenOption(actor.Character, content, optionId);
            if (chosen?.Mechanics is null)
            {
                continue;
            }

            var optionKey = chosen.Option.Id.ToLowerInvariant();
            if (optionKey == "eldritch-smite")
            {
                var slotLevel = OptionMechanicsRules.FindLowestRemainingSpellSlotLevel(actor.Character);
                if (slotLevel is null || !OptionMechanicsRules.TrySpendSpellSlot(actor.Character, slotLevel.Value, out var spentCharacter))
                {
                    continue;
                }

                var marked = MarkTurnOption(actor, optionId);
                marked = marked with { Character = spentCharacter };
                state = ReplaceCombatant(state, marked);
                var expression = new DiceExpression(1 + slotLevel.Value, 8, 0);
                if (isCrit)
                {
                    expression = expression with { Count = expression.Count * 2 };
                }

                var (damageRoll, nextRng) = rng.Roll(expression);
                rng = nextRng;
                state = ApplyDamageToState(state, targetId, damageRoll.Total, DamageType.Force, content, out var taken, events);
                totalDamage += taken;
                events.Add(new CombatEvent("option_damage", actorId, targetId, taken, $"eldritch-smite:{DamageType.Force}"));
                if (state.Combatants.TryGetValue(targetId, out var liveTarget) &&
                    liveTarget.Size <= Size.Huge &&
                    !liveTarget.IsDead &&
                    liveTarget.Hp > 0)
                {
                    state = ReplaceCombatant(state, ApplyCondition(liveTarget, "prone", actorId, 10, content));
                    events.Add(new CombatEvent("condition_applied", actorId, targetId, null, "prone"));
                }
            }
            else if (optionKey == "lifedrinker")
            {
                if (!OptionMechanicsRules.TrySpendHitDie(actor.Character, content, out var spentCharacter))
                {
                    continue;
                }

                var damageType = DamageType.Necrotic;
                if (!string.IsNullOrWhiteSpace(action.OptionDamageType) &&
                    Enum.TryParse<DamageType>(action.OptionDamageType, ignoreCase: true, out var requested) &&
                    requested is DamageType.Necrotic or DamageType.Psychic or DamageType.Radiant)
                {
                    damageType = requested;
                }

                var marked = MarkTurnOption(actor, optionId);
                marked = marked with { Character = spentCharacter };
                state = ReplaceCombatant(state, marked);
                var expression = new DiceExpression(1, 6, 0);
                if (isCrit)
                {
                    expression = expression with { Count = expression.Count * 2 };
                }

                var (damageRoll, nextRng) = rng.Roll(expression);
                rng = nextRng;
                state = ApplyDamageToState(state, targetId, damageRoll.Total, damageType, content, out var taken, events);
                totalDamage += taken;
                events.Add(new CombatEvent("option_damage", actorId, targetId, taken, $"lifedrinker:{damageType}"));
                var liveActor = state.Combatants[actorId];
                var hitDieSize = 8;
                if (liveActor.Character is not null &&
                    content.Classes.TryGetValue(liveActor.Character.ClassId, out var actorClass))
                {
                    hitDieSize = actorClass.HitDie;
                }

                var (healDie, afterHealRng) = rng.NextDie(hitDieSize);
                rng = afterHealRng;
                var healAmount = Math.Max(1, healDie + liveActor.AbilityScores.Modifier(Ability.Constitution));
                var newHp = Math.Min(liveActor.MaxHp, liveActor.Hp + healAmount);
                var healedCharacter = liveActor.Character is null
                    ? null
                    : liveActor.Character with { CurrentHp = newHp };
                state = ReplaceCombatant(state, liveActor with { Hp = newHp, Character = healedCharacter });
                events.Add(new CombatEvent("healed", actorId, actorId, newHp - liveActor.Hp, "lifedrinker"));
            }
        }

        return state;
    }

    private static CombatantState MarkTurnOption(CombatantState combatant, string optionId)
    {
        return combatant.UsedTurnOptions.Contains(optionId, StringComparer.OrdinalIgnoreCase)
            ? combatant
            : combatant with { UsedTurnOptions = combatant.UsedTurnOptions.Append(optionId).ToArray() };
    }

    private static CombatState ApplyWeaponHitBonuses(
        CombatState state,
        Guid actorId,
        Guid targetId,
        CombatAction action,
        bool isPactWeaponAttack,
        bool isCrit,
        CharacterEffectModifiers effects,
        DamageType weaponDamageType,
        GameContent content,
        ref RngState rng,
        List<CombatEvent> events,
        ref int totalDamage)
    {
        foreach (var rule in effects.WeaponHitBonuses)
        {
            if (!state.Combatants.TryGetValue(actorId, out var actor) ||
                !state.Combatants.TryGetValue(targetId, out var target) ||
                target.IsDead ||
                target.Hp <= 0)
            {
                break;
            }

            if (rule.PactWeaponOnly && !isPactWeaponAttack)
            {
                continue;
            }

            if (rule.SneakAttackOnly)
            {
                if (actor.Character is null)
                {
                    continue;
                }

                var weapon = InventoryRules.GetEquippedWeapon(actor.Character.Inventory, content.Items);
                var props = weapon?.Definition.Mechanics?.Weapon?.Properties ?? Array.Empty<WeaponProperty>();
                var category = weapon?.Definition.Mechanics?.Weapon?.Category ?? string.Empty;
                if (weapon is null ||
                    (!props.Contains(WeaponProperty.Finesse) && !category.Contains("Ranged", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (!IsSneakAttackEligible(state, actor, target, content))
                {
                    continue;
                }
            }

            if (rule.TargetMissingHpOnly && target.Hp >= target.MaxHp)
            {
                continue;
            }

            if (rule.OncePerTurn && actor.UsedTurnOptions.Contains(rule.Id, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var damageType = weaponDamageType;
            if (rule.DamageTypes.Count > 0)
            {
                if (!string.IsNullOrWhiteSpace(action.OptionDamageType) &&
                    Enum.TryParse<DamageType>(action.OptionDamageType, ignoreCase: true, out var requested) &&
                    rule.DamageTypes.Contains(requested))
                {
                    damageType = requested;
                }
                else
                {
                    damageType = rule.DamageTypes[0];
                }
            }

            var expression = DiceExpression.Parse(rule.Dice);
            if (rule.SneakAttackOnly)
            {
                var cunningCost = GetCunningStrikeDiceCost(action.OnHitOptions);
                if (cunningCost > 0)
                {
                    var remainingDice = expression.Count - cunningCost;
                    if (remainingDice <= 0)
                    {
                        continue;
                    }

                    expression = expression with { Count = remainingDice };
                }
            }

            if (isCrit)
            {
                expression = expression with { Count = expression.Count * 2 };
            }

            var (roll, nextRng) = rng.Roll(expression);
            rng = nextRng;
            state = ApplyDamageToState(state, targetId, roll.Total, damageType, content, out var taken, events);
            totalDamage += taken;
            events.Add(new CombatEvent("option_damage", actorId, targetId, taken, $"{rule.Id}:{damageType}"));
            if (rule.OncePerTurn && state.Combatants.TryGetValue(actorId, out var markedActor))
            {
                state = ReplaceCombatant(state, MarkTurnOption(markedActor, rule.Id));
            }
        }

        return state;
    }

    private static CombatState TryResolveHordeBreaker(
        CombatState state,
        Guid actorId,
        Guid originalTargetId,
        int maxRange,
        CombatContext context,
        ref RngState rng,
        List<CombatEvent> events)
    {
        if (!state.Combatants.TryGetValue(actorId, out var actor) ||
            actor.Character is null ||
            !state.Combatants.TryGetValue(originalTargetId, out var originalTarget))
        {
            return state;
        }

        var effects = CharacterEffectRules.Derive(actor.Character, context.Content);
        if (!effects.AllowsHordeBreaker || actor.UsedTurnOptions.Contains("horde-breaker", StringComparer.OrdinalIgnoreCase))
        {
            return state;
        }

        var candidate = state.Combatants.Values
            .Where(c =>
                c.Id != originalTargetId &&
                !c.IsDead &&
                c.Hp > 0 &&
                !string.Equals(c.Team, actor.Team, StringComparison.OrdinalIgnoreCase) &&
                !actor.AttackedThisTurn.Contains(c.Id) &&
                ChebyshevDistance(originalTarget.Position, c.Position) <= 1 &&
                GridDistanceFeet(actor.Position, c.Position) <= maxRange)
            .OrderBy(c => c.Id)
            .FirstOrDefault();
        if (candidate is null)
        {
            return state;
        }

        state = ReplaceCombatant(state, MarkTurnOption(actor, "horde-breaker"));
        events.Add(new CombatEvent("horde_breaker", actorId, candidate.Id));
        var attack = ResolveAttack(
            state,
            state.Combatants[actorId],
            new CombatAction(CombatActionKind.Attack, actorId, TargetId: candidate.Id),
            context,
            rng,
            consumeAction: false,
            freeAttack: true);
        if (attack.Success)
        {
            state = attack.State;
            rng = attack.Rng;
            events.AddRange(attack.Events ?? Array.Empty<CombatEvent>());
        }

        return state;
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
        var save = RollSavingThrow(target, saveAbility, saveDc, context.Content, rng, combatState: state);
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
                amount = ApplyEvasionDamage(target, saveAbility, save.Success, amount, context.Content);
                state = ApplyDamageToState(state, target.Id, amount, part.DamageType, context.Content, out var damageTaken, events);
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

    private static CombatResult ResolveHide(
        CombatState state,
        CombatantState actor,
        CombatContext context,
        RngState rng,
        bool bonusAction = false)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) ||
            (bonusAction ? allowances.BonusActions < 1 : allowances.Actions < 1))
        {
            return Fail(state, rng, bonusAction ? "No Bonus Action remaining." : "No Action remaining.");
        }

        if (actor.Character is null)
        {
            return Fail(state, rng, "Only characters can hide.");
        }

        if (state.HiddenStates.ContainsKey(actor.Id))
        {
            return Fail(state, rng, "You are already hidden.");
        }

        if (context.Scene is null)
        {
            return Fail(state, rng, "No active scene to hide in.");
        }

        var doors = context.Exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>();
        var hostiles = state.Combatants.Values
            .Where(other =>
                other.Id != actor.Id &&
                !other.IsDead &&
                other.Hp > 0 &&
                !string.Equals(other.Team, actor.Team, StringComparison.OrdinalIgnoreCase))
            .Select(other => other.Position)
            .ToArray();
        var eligibility = StealthRules.CheckHideEligibility(context.Scene, context.Content, doors, actor.Position, hostiles);
        if (!eligibility.Allowed)
        {
            return Fail(state, rng, eligibility.Reason ?? "You cannot hide here.");
        }

        state = WithAllowances(
            state,
            actor.Id,
            bonusAction
                ? allowances with { BonusActions = allowances.BonusActions - 1 }
                : allowances with { Actions = allowances.Actions - 1 });
        var check = StealthRules.RollCharacterStealth(actor.Character, context.Content, rng);
        rng = check.NextRngState;
        var events = new List<CombatEvent>
        {
            new("skill_check", actor.Id, null, check.Total, $"{SkillIds.Stealth}:{StealthRules.HideDc}:{(check.Success ? "success" : "failure")}"),
        };
        if (!check.Success)
        {
            events.Add(new CombatEvent("hide_failed", actor.Id, null, check.Total, "check"));
            return new CombatResult(state, rng, true, null, events);
        }

        var noticed = state.Combatants.Values.Any(other =>
            other.Id != actor.Id &&
            !other.IsDead &&
            other.Hp > 0 &&
            !string.Equals(other.Team, actor.Team, StringComparison.OrdinalIgnoreCase) &&
            StealthRules.GetCombatantPassivePerception(other, context.Content) >= check.Total);
        if (noticed)
        {
            events.Add(new CombatEvent("hide_failed", actor.Id, null, check.Total, "noticed"));
            return new CombatResult(state, rng, true, null, events);
        }

        state = state.WithHiddenCreature(actor.Id, check.Total);
        state = state.WithCombatant(StealthRules.ApplyHiddenEffect(state.Combatants[actor.Id]));
        events.Add(new CombatEvent("hidden", actor.Id, null, check.Total, "hidden"));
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

        var distanceSquares = ChebyshevDistance(actor.Position, destination);
        var isProne = HasConditionById(actor, "prone");
        if (distanceSquares <= 0)
        {
            return isProne
                ? ResolveStandUp(state, actor, allowances, context.Content, rng)
                : Fail(state, rng, "Destination is the current position.");
        }

        if (IsSpeedZero(actor, context.Content))
        {
            return Fail(state, rng, "Creature speed is 0.");
        }

        if (context.Scene is not null && ExplorationRules.IsBlockingTerrain(context.Scene, destination.X, destination.Y, destination.Z))
        {
            return Fail(state, rng, "Destination is blocked.");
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

        if (isProne)
        {
            // Crawling costs 1 extra foot per foot moved and does not stand the creature up.
            costFeet *= 2;
        }

        if (costFeet > allowances.MovementFeet)
        {
            return Fail(state, rng, isProne ? "Insufficient movement remaining to crawl there." : "Insufficient movement remaining.");
        }

        var opportunityReactors = FindOpportunityAttackReactors(state, actor.Id, actor.Position, destination, context);
        if (opportunityReactors.Count > 0)
        {
            var suspended = new SuspendedCombatStep(
                SuspendedStepKind.CompleteMove,
                actor.Id,
                Destination: destination,
                CostFeet: costFeet);
            var frame = new PendingReaction(
                Guid.NewGuid(),
                PendingReactionKind.OpportunityAttack,
                $"Opportunity attack against {actor.Name}",
                actor.Id,
                opportunityReactors[0],
                opportunityReactors.Skip(1).ToArray(),
                suspended);
            state = state with
            {
                Phase = CombatPhase.AwaitingReaction,
                PendingReactions = state.PendingReactions.Append(frame).ToArray(),
            };
            return new CombatResult(
                state,
                rng,
                true,
                null,
                new[] { new CombatEvent("reaction_requested", opportunityReactors[0], actor.Id, null, "opportunity_attack") });
        }

        var moveEvents = new List<CombatEvent>();
        state = CompleteMoveStep(state, actor.Id, destination, costFeet, context.Content, moveEvents);
        return new CombatResult(state, rng, true, null, moveEvents);
    }

    private static CombatResult ResolveStandUp(
        CombatState state,
        CombatantState actor,
        CombatantAllowances allowances,
        GameContent content,
        RngState rng)
    {
        if (!HasConditionById(actor, "prone"))
        {
            return Fail(state, rng, "Already standing.");
        }

        if (IsSpeedZero(actor, content))
        {
            return Fail(state, rng, "Creature speed is 0.");
        }

        var speed = EffectiveSpeed(actor, content);
        var costFeet = Math.Max(5, ((speed / 2) / 5) * 5);
        if (costFeet > allowances.MovementFeet)
        {
            return Fail(state, rng, $"Insufficient movement remaining to stand up ({costFeet} ft required).");
        }

        var updated = ReplaceCombatant(state, RemoveCondition(actor, "prone"));
        updated = WithAllowances(updated, actor.Id, allowances with { MovementFeet = allowances.MovementFeet - costFeet });
        return new CombatResult(updated, rng, true, null, new[] { new CombatEvent("stood_up", actor.Id, null, costFeet) });
    }

    private static bool HasConditionById(CombatantState combatant, string conditionId)
        => combatant.ActiveEffects.Any(effect => string.Equals(effect.ConditionId, conditionId, StringComparison.OrdinalIgnoreCase));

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

    private static CombatResult ResolveFlee(CombatState state, CombatantState actor, RngState rng)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) || allowances.Actions < 1)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        allowances = allowances with { Actions = allowances.Actions - 1 };
        state = WithAllowances(state, actor.Id, allowances);
        var opponents = state.Combatants.Values
            .Where(other => other.Id != actor.Id &&
                            !other.IsDead &&
                            other.Hp > 0 &&
                            !string.Equals(other.Team, actor.Team, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var allUnseen = opponents.Length == 0 || opponents.All(opponent => state.HiddenStates.ContainsKey(opponent.Id));
        if (allUnseen)
        {
            return new CombatResult(
                state with { Phase = CombatPhase.Ended },
                rng,
                true,
                null,
                new[] { new CombatEvent("fled", actor.Id, null, null, "no visible pursuers") });
        }

        var dexModifier = actor.AbilityScores.Modifier(Ability.Dexterity);
        var (roll, nextRng) = rng.RollD20(AdvantageState.Normal, dexModifier);
        const int fleeDc = 12;
        if (roll.Total >= fleeDc)
        {
            return new CombatResult(
                state with { Phase = CombatPhase.Ended },
                nextRng,
                true,
                null,
                new[] { new CombatEvent("fled", actor.Id, null, roll.Total, "escaped") });
        }

        return new CombatResult(
            state,
            nextRng,
            true,
            null,
            new[] { new CombatEvent("flee_failed", actor.Id, null, roll.Total, $"DC {fleeDc}") });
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

    private static CombatResult ResolveHelp(CombatState state, CombatantState actor, CombatAction action, RngState rng, bool consumeAction = true)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) ||
            (consumeAction ? allowances.Actions < 1 : allowances.Reactions < 1))
        {
            return Fail(state, rng, consumeAction ? "No Action remaining." : "No Reaction remaining.");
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

        allowances = consumeAction
            ? allowances with { Actions = allowances.Actions - 1 }
            : allowances with { Reactions = allowances.Reactions - 1 };
        state = WithAllowances(state, actor.Id, allowances);
        state = ReplaceCombatant(state, target with { HasHelpAdvantage = true });
        return new CombatResult(state, rng, true, null, new[] { new CombatEvent("helped", actor.Id, target.Id) });
    }

    private static CombatResult ResolveGrappleOrShove(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng,
        bool prone,
        bool consumeAction = true)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) ||
            (consumeAction ? allowances.Actions < 1 : allowances.Reactions < 1))
        {
            return Fail(state, rng, consumeAction ? "No Action remaining." : "No Reaction remaining.");
        }

        if (action.TargetId is not { } targetId || !state.Combatants.TryGetValue(targetId, out var target) || target.IsDead)
        {
            return Fail(state, rng, "Grapple/Shove requires a valid target.");
        }

        var dc = 8 + ProficiencyBonus.ForLevel(actor.Character?.Level ?? 1) + actor.AbilityScores.Modifier(Ability.Strength);
        var saveAbility = action.SaveAbility ?? Ability.Strength;
        allowances = consumeAction
            ? allowances with { Actions = allowances.Actions - 1 }
            : allowances with { Reactions = allowances.Reactions - 1 };
        state = WithAllowances(state, actor.Id, allowances);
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

    private static CombatResult AdvanceTurn(CombatState state, GameContent content, RngState rng)
    {
        var events = new List<CombatEvent>();
        var order = state.InitiativeOrder;
        var index = state.CurrentTurnIndex;
        var round = state.Round;
        CombatState updated = state;
        if (state.CurrentActorId is { } endingActorId)
        {
            events.Add(new CombatEvent("turn_ended", endingActorId));
            foreach (var marked in updated.Combatants.Values.Where(c => c.MultiattackDefenseSourceId == endingActorId).ToArray())
            {
                updated = ReplaceCombatant(updated, marked with { MultiattackDefenseSourceId = null });
            }

            if (updated.Combatants.TryGetValue(endingActorId, out var endingCombatant))
            {
                var turnScoped = new[] { "reckless-attack-2", "steady-aim-3", "superior-hunters-defense" }
                    .Select(id => ClassFeatureRules.FeatureEffectId(id))
                    .Append("feature:supreme-sneak")
                    .ToArray();
                if (endingCombatant.ActiveEffects.Any(effect => turnScoped.Contains(effect.Id, StringComparer.OrdinalIgnoreCase)))
                {
                    var remainingEffects = endingCombatant.ActiveEffects
                        .Where(effect => !turnScoped.Contains(effect.Id, StringComparer.OrdinalIgnoreCase))
                        .ToArray();
                    endingCombatant = endingCombatant with { ActiveEffects = remainingEffects };
                    if (endingCombatant.Character is not null)
                    {
                        endingCombatant = endingCombatant with { Character = endingCombatant.Character with { ActiveEffects = remainingEffects } };
                    }

                    updated = ReplaceCombatant(updated, endingCombatant);
                }
            }
        }
        for (var attempts = 0; attempts < order.Count + 1; attempts++)
        {
            index++;
            if (index >= order.Count)
            {
                if (round == 1)
                {
                    order = order.Distinct().ToArray();
                }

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
                UsedTurnOptions = Array.Empty<string>(),
                ExtraAttacksRemaining = 0,
                AttackedThisTurn = Array.Empty<Guid>(),
                MultiattackDefenseSourceId = null,
            };
            if (startActor.ReadiedAction is { } expiredReadied)
            {
                startActor = startActor with { ReadiedAction = null };
                events.Add(new CombatEvent("readied_action_expired", startActor.Id, null, null, expiredReadied.Payload.SpellId ?? expiredReadied.Payload.Kind.ToString()));
                if (startActor.Character is not null &&
                    expiredReadied.Payload.Kind == CombatActionKind.CastSpell &&
                    string.Equals(startActor.Character.Spellcasting.ActiveConcentrationSpellId, expiredReadied.Payload.SpellId, StringComparison.OrdinalIgnoreCase))
                {
                    var (endedCharacter, endedSpellId) = SpellRules.EndConcentration(startActor.Character);
                    startActor = startActor with { Character = endedCharacter };
                    events.Add(new CombatEvent("concentration_ended", startActor.Id, null, null, endedSpellId));
                }
            }

            updated = ClearMasteryDebuffsFromSource(updated, startActor.Id);
            if (!startActor.IsDead && startActor.Hp <= 0 && !startActor.IsStable && startActor.IsPlayerCharacter)
            {
                startActor = ResolveDeathSave(startActor, content, ref rng, events);
            }

            updated = ReplaceCombatant(updated, startActor);
            if (!startActor.IsDead &&
                startActor.Hp > 0 &&
                !string.Equals(startActor.Team, "party", StringComparison.OrdinalIgnoreCase))
            {
                var nimbusPaladin = updated.Combatants.Values.FirstOrDefault(candidate =>
                    candidate.IsPlayerCharacter &&
                    candidate.Character is not null &&
                    !candidate.IsDead &&
                    candidate.Hp > 0 &&
                    !string.Equals(candidate.Team, startActor.Team, StringComparison.OrdinalIgnoreCase) &&
                    ClassFeatureRules.HasFeatureEffect(candidate.ActiveEffects, "holy-nimbus") &&
                    GridDistanceFeet(candidate.Position, startActor.Position) <= 30);
                if (nimbusPaladin?.Character is not null)
                {
                    var nimbusDamage = Math.Max(1, nimbusPaladin.AbilityScores.Modifier(Ability.Charisma) + ProficiencyBonus.ForLevel(nimbusPaladin.Character.Level));
                    updated = ApplyDamageToState(updated, startActor.Id, nimbusDamage, DamageType.Radiant, content, out var nimbusTaken, events);
                    events.Add(new CombatEvent("feature_damage", nimbusPaladin.Id, startActor.Id, nimbusTaken, "Holy Nimbus"));
                    startActor = updated.Combatants[startActor.Id];
                }
            }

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

    private static CombatantState ResolveDeathSave(CombatantState combatant, GameContent content, ref RngState rng, List<CombatEvent> events)
    {
        var (natural, next) = rng.NextDie(20);
        rng = next;
        if (natural >= 18 &&
            combatant.Character is not null &&
            CharacterEffectRules.Derive(combatant.Character, content).HasPassiveFeature("survivor"))
        {
            natural = 20;
        }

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
        out int damageTaken,
        List<CombatEvent>? events = null)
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

        if (ClassFeatureRules.HasFeatureEffect(target.ActiveEffects, "rage-1") &&
            damageType is DamageType.Bludgeoning or DamageType.Piercing or DamageType.Slashing)
        {
            damage /= 2;
        }

        if (ClassFeatureRules.HasFeatureEffect(target.ActiveEffects, "superior-hunters-defense"))
        {
            damage /= 2;
        }

        if (damage > 0 && target.Character is not null)
        {
            var targetEffects = CharacterEffectRules.Derive(target.Character, content);
            var hasReaction = state.Allowances.TryGetValue(targetId, out var targetAllowance) && targetAllowance.Reactions > 0 && !IsIncapacitated(target, content);
            if (hasReaction && targetEffects.HasPassiveFeature("uncanny-dodge-5"))
            {
                damage /= 2;
                state = WithAllowances(state, targetId, targetAllowance! with { Reactions = targetAllowance.Reactions - 1 });
                events?.Add(new CombatEvent("feature_activated", targetId, null, damage, "Uncanny Dodge"));
            }
            else if (hasReaction &&
                     targetEffects.HasPassiveFeature("deflect-attacks-3") &&
                     (damageType is DamageType.Bludgeoning or DamageType.Piercing or DamageType.Slashing ||
                      targetEffects.HasPassiveFeature("deflect-energy-13")))
            {
                var reduction = 5 + target.AbilityScores.Modifier(Ability.Dexterity) + ClassFeatureRules.GetClassLevel(target.Character, "monk");
                var reduced = Math.Max(0, damage - Math.Max(0, reduction));
                events?.Add(new CombatEvent("feature_activated", targetId, null, damage - reduced, "Deflect Attacks"));
                damage = reduced;
                state = WithAllowances(state, targetId, targetAllowance! with { Reactions = targetAllowance.Reactions - 1 });
            }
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
                else if (TryTriggerProtectorsWard(ref state, target, content, events))
                {
                    updated = target with { TempHp = target.TempHp - tempAbsorb, Hp = 1 };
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
        if (updated.IsDead || updated.Hp <= 0)
        {
            updated = updated with { ReadiedAction = null };
        }

        return ReplaceCombatant(state, updated);
    }

    private static bool TryTriggerProtectorsWard(
        ref CombatState state,
        CombatantState target,
        GameContent content,
        List<CombatEvent>? events)
    {
        foreach (var warden in state.Combatants.Values.OrderBy(c => c.Id))
        {
            if (!warden.IsPlayerCharacter ||
                warden.Character is null ||
                warden.IsDead ||
                warden.Hp <= 0 ||
                !string.Equals(warden.Team, target.Team, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!warden.Character.OptionState.ProtectorWardIds.Contains(target.Id) ||
                !OptionMechanicsRules.HasOption(warden.Character, content, "gift-of-the-protectors"))
            {
                continue;
            }

            var resourceKey = OptionMechanicsRules.GetOptionResourceKey("gift-of-the-protectors");
            var used = warden.Character.Progression.FeatureResourceUses.TryGetValue(resourceKey, out var value) ? value : 0;
            if (used >= 1)
            {
                continue;
            }

            var uses = new Dictionary<string, int>(warden.Character.Progression.FeatureResourceUses, StringComparer.OrdinalIgnoreCase)
            {
                [resourceKey] = used + 1,
            };
            var updatedWardenCharacter = warden.Character with
            {
                Progression = warden.Character.Progression with { FeatureResourceUses = uses },
            };
            state = ReplaceCombatant(state, warden with { Character = updatedWardenCharacter });
            events?.Add(new CombatEvent("ward_triggered", warden.Id, target.Id, 1, "gift-of-the-protectors"));
            return true;
        }

        return false;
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

        var indefinite = persistent || string.Equals(conditionId, "prone", StringComparison.OrdinalIgnoreCase);
        var duration = indefinite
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
        updated = BreakConcentrationIfIncapacitatedOrDead(updated, content);
        if (IsIncapacitated(updated, content))
        {
            updated = updated with { ReadiedAction = null };
        }

        return updated;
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

    private static int ApplyEvasionDamage(CombatantState target, Ability saveAbility, bool saved, int amount, GameContent content)
    {
        if (target.Character is null || saveAbility != Ability.Dexterity || IsIncapacitated(target, content))
        {
            return amount;
        }

        var effects = CharacterEffectRules.Derive(target.Character, content);
        return effects.HasPassiveFeature("evasion-7") ? (saved ? 0 : amount / 2) : amount;
    }

    private static (bool Success, int Total, RngState Rng) RollSavingThrow(
        CombatantState target,
        Ability ability,
        int dc,
        GameContent content,
        RngState rng,
        bool extraDisadvantage = false,
        CombatState? combatState = null)
    {
        var mechanics = GetActiveConditionMechanics(target, content).ToList();
        if (mechanics.Any(m => m.AutoFailSaves?.Contains(ability) == true) || IsIncapacitated(target, content))
        {
            return (false, 0, rng);
        }

        var disadvantage = mechanics.Any(m => m.SaveDisadvantage?.Contains(ability) == true) || extraDisadvantage;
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

        if (ClassFeatureRules.HasFeatureEffect(target.ActiveEffects, "rage-1") && ability == Ability.Strength)
        {
            advantageStates.Add(AdvantageState.Advantage);
        }

        var bonus = target.SavingThrowBonuses.TryGetValue(ability, out var saveBonus)
            ? saveBonus
            : target.AbilityScores.Modifier(ability);
        bonus -= target.Exhaustion * 2;
        bonus += GetActiveEffectRollBonus(target.ActiveEffects);
        if (combatState is not null &&
            target.Character is not null &&
            !IsIncapacitated(target, content))
        {
            foreach (var paladin in combatState.Combatants.Values)
            {
                if (paladin.Id == target.Id ||
                    paladin.Character is null ||
                    paladin.IsDead ||
                    paladin.Hp <= 0 ||
                    !string.Equals(paladin.Team, target.Team, StringComparison.OrdinalIgnoreCase) ||
                    IsIncapacitated(paladin, content))
                {
                    continue;
                }

                var paladinEffects = CharacterEffectRules.Derive(paladin.Character, content);
                if (!paladinEffects.HasPassiveFeature("aura-of-protection-6"))
                {
                    continue;
                }

                var auraRange = paladinEffects.HasPassiveFeature("aura-expansion-18") ? 30 : 10;
                if (GridDistanceFeet(paladin.Position, target.Position) <= auraRange)
                {
                    bonus += paladin.AbilityScores.Modifier(Ability.Charisma);
                }
            }
        }

        var (roll, next) = rng.RollD20(ModifierRules.AggregateAdvantage(advantageStates), bonus);
        var total = roll.Total;
        if (target.Character is not null &&
            ability == Ability.Strength &&
            CharacterEffectRules.Derive(target.Character, content).HasPassiveFeature("indomitable-might-18"))
        {
            total = Math.Max(total, target.Character.AbilityScores[Ability.Strength]);
        }

        return (total >= dc, total, next);
    }

    private static AdvantageState GetAttackAdvantage(
        CombatantState actor,
        CombatantState target,
        GameContent content,
        bool isOpportunityAttack = false)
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

        if (ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "rage-1") ||
            ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "reckless-attack-2") ||
            ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "steady-aim-3") ||
            ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "studied-attacks-13", target.Id.ToString()))
        {
            states.Add(AdvantageState.Advantage);
        }

        if (actor.Character is not null &&
            CharacterEffectRules.Derive(actor.Character, content).HasPassiveFeature("precise-hunter-17") &&
            ClassFeatureRules.HasFeatureEffect(actor.ActiveEffects, "favored-enemy-1", target.Id.ToString()))
        {
            states.Add(AdvantageState.Advantage);
        }

        if (ClassFeatureRules.HasFeatureEffect(target.ActiveEffects, "reckless-attack-2"))
        {
            states.Add(AdvantageState.Advantage);
        }

        var targetEffects = target.Character is not null
            ? CharacterEffectRules.Derive(target.Character, content)
            : null;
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

            if (targetEffects?.HasPassiveFeature("elusive-18") == true &&
                !IsIncapacitated(target, content))
            {
                states.RemoveAll(state => state == AdvantageState.Advantage);
            }
        }

        if (targetEffects is not null && isOpportunityAttack && targetEffects.OpportunityAttackDisadvantage)
        {
            states.Add(AdvantageState.Disadvantage);
        }

        if (targetEffects?.HasPassiveFeature("elusive-18") == true && !IsIncapacitated(target, content))
        {
            states.RemoveAll(state => state == AdvantageState.Advantage);
        }

        if (target.MultiattackDefenseSourceId == actor.Id)
        {
            states.Add(AdvantageState.Disadvantage);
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

    private static int RollDamageExpression(ref RngState rng, DiceExpression expression, int? minimumDie)
    {
        var total = expression.Modifier;
        for (var index = 0; index < expression.Count; index++)
        {
            var (value, next) = rng.NextDie(expression.Sides);
            rng = next;
            if (minimumDie is { } minimum && value < minimum)
            {
                value = minimum;
            }

            total += value;
        }

        return total;
    }

    private static int? GetWeaponDamageDieMinimum(
        CharacterEffectModifiers? effects,
        ItemDefinition? weaponDef,
        CombatantState actor,
        bool offhandAttack)
    {
        if (effects is null ||
            weaponDef?.Mechanics?.Weapon is not { } weapon ||
            offhandAttack ||
            effects.WeaponDamageDieMinimums.Count == 0)
        {
            return null;
        }

        var props = weapon.Properties ?? Array.Empty<WeaponProperty>();
        var category = weapon.Category ?? string.Empty;
        if (!category.Contains("Melee", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var isTwoHanded = props.Contains(WeaponProperty.TwoHanded);
        var isVersatile = props.Contains(WeaponProperty.Versatile);
        if (!isTwoHanded && !isVersatile)
        {
            return null;
        }

        if (isVersatile &&
            !isTwoHanded &&
            actor.Character is not null &&
            InventoryRules.GetEquippedEntries(actor.Character.Inventory, EquipmentSlot.OffHand).Count > 0)
        {
            return null;
        }

        var matching = effects.WeaponDamageDieMinimums
            .Where(rule => rule.Scope.Contains("two-handed-melee", StringComparison.OrdinalIgnoreCase))
            .Select(rule => rule.Minimum)
            .DefaultIfEmpty(0)
            .Max();
        return matching > 1 ? matching : null;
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
            var updatedTarget = target with { Character = check.Character };
            if (updatedTarget.ReadiedAction is { Payload.Kind: CombatActionKind.CastSpell } lostReadied)
            {
                updatedTarget = updatedTarget with { ReadiedAction = null };
                events.Add(new CombatEvent("readied_action_lost", target.Id, null, null, lostReadied.Payload.SpellId ?? "readied_spell"));
            }

            state = ReplaceCombatant(state, updatedTarget);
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
                                 ExplorationRules.IsBlockingTerrain(sc, next.X, next.Y, next.Z));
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
        var hasTwf = CharacterEffectRules.Derive(actor.Character, content).LightWeaponBonusAttackAbilityDamage ||
                     actor.Character.Progression.FeatIds.Contains("two-weapon-fighting", StringComparer.OrdinalIgnoreCase);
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

    private static int GridDistanceFeet(GridPosition a, GridPosition b)
        => ChebyshevDistance(a, b) * 5;

    private static int ChebyshevDistance(GridPosition a, GridPosition b)
        => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
}

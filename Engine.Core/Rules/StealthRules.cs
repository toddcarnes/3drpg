// <copyright file="StealthRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Result of checking whether a creature may attempt the Hide action.</summary>
/// <param name="Allowed">Whether hiding is currently allowed.</param>
/// <param name="Reason">Player-facing failure reason when not allowed.</param>
public sealed record HideEligibilityResult(bool Allowed, string? Reason = null);

/// <summary>Result of rolling a monster skill check.</summary>
/// <param name="Total">Check total.</param>
/// <param name="Dc">Target DC.</param>
/// <param name="Success">Whether the total meets the DC.</param>
/// <param name="NextRngState">Updated deterministic RNG state.</param>
public sealed record MonsterSkillCheckResult(int Total, int Dc, bool Success, RngState NextRngState);

/// <summary>Computed surprise flags at combat start.</summary>
/// <param name="PlayerSurprised">Player character surprise flags keyed by character id.</param>
/// <param name="MonsterSurprised">Monster surprise flags aligned with the spawn list.</param>
public sealed record SurpriseDetermination(
    IReadOnlyDictionary<Guid, bool> PlayerSurprised,
    IReadOnlyList<bool> MonsterSurprised);

/// <summary>
/// Pure visibility, hiding, and surprise rules shared by exploration, combat, and the server.
/// </summary>
public static class StealthRules
{
    /// <summary>Hide action fixed DC from SRD 5.2.1.</summary>
    public const int HideDc = 15;

    /// <summary>Stable active-effect id used to represent Hidden's Invisible condition.</summary>
    public const string HiddenEffectId = "hidden-invisible";

    /// <summary>
    /// Gets whether a cell is concealed by terrain or darkness for hiding purposes.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="doors">Runtime door states.</param>
    /// <param name="position">Cell to check.</param>
    /// <returns>True when the cell provides concealment or heavy obscuration.</returns>
    public static bool IsConcealedOrDark(
        SceneDefinition scene,
        GameContent content,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(doors);
        if (ExplorationRules.ProvidesConcealment(scene, position.X, position.Y, position.Z))
        {
            return true;
        }

        var exploration = new ExplorationState { Doors = doors };
        return ExplorationRules.GetLightLevel(scene, content, exploration, position) == LightLevel.Darkness;
    }

    /// <summary>
    /// Gets whether any adjacent cell or closed door provides opaque cover.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="doors">Runtime door states.</param>
    /// <param name="position">Hider cell.</param>
    /// <returns>True when opaque cover is adjacent.</returns>
    public static bool HasAdjacentCover(
        SceneDefinition scene,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(doors);
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                var nx = position.X + dx;
                var ny = position.Y + dy;
                var layer = scene.GetLayer(position.Z);
                if (layer is null || nx < 0 || ny < 0 || ny >= layer.TerrainRows.Count || nx >= layer.TerrainRows[ny].Length)
                {
                    continue;
                }

                var door = scene.Doors.FirstOrDefault(d => d.X == nx && d.Y == ny && d.Z == position.Z);
                if (door is not null)
                {
                    if (!(doors.TryGetValue(door.Id, out var state) && state.Open))
                    {
                        return true;
                    }

                    continue;
                }

                if (ExplorationRules.BlocksSight(scene, nx, ny, position.Z))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Checks whether a creature can attempt Hide at its current cell.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="doors">Runtime door states.</param>
    /// <param name="position">Hider cell.</param>
    /// <param name="hostilePositions">Living hostile observer cells.</param>
    /// <returns>Eligibility result.</returns>
    public static HideEligibilityResult CheckHideEligibility(
        SceneDefinition scene,
        GameContent content,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        GridPosition position,
        IReadOnlyList<GridPosition> hostilePositions)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(doors);
        ArgumentNullException.ThrowIfNull(hostilePositions);
        var concealed = IsConcealedOrDark(scene, content, doors, position);
        var anyHostileLos = hostilePositions.Any(hostile => ExplorationRules.HasLineOfSight(scene, doors, hostile, position));
        if (concealed)
        {
            return new HideEligibilityResult(true);
        }

        if (hostilePositions.Count == 0)
        {
            return HasAdjacentCover(scene, doors, position)
                ? new HideEligibilityResult(true)
                : new HideEligibilityResult(false, "You need concealment, darkness, or cover to hide.");
        }

        if (!anyHostileLos)
        {
            return new HideEligibilityResult(true);
        }

        return new HideEligibilityResult(false, "You cannot hide while an enemy can see you.");
    }

    /// <summary>
    /// Rolls a character's Dexterity (Stealth) check against the Hide DC, including armor Stealth Disadvantage.
    /// </summary>
    /// <param name="character">Hiding character.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Check result.</returns>
    public static CheckResult RollCharacterStealth(Character character, GameContent content, RngState rng)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var derived = SkillRules.DeriveProficiencies(character.ProficiencyGrants);
        var checkContext = new CheckContext(character.AbilityScores, character.Level, derived);
        var modifiers = CharacterEffectRules.GetCheckModifiers(character, content, SkillIds.Stealth, Ability.Dexterity).ToList();
        if (HasArmorStealthDisadvantage(character, content))
        {
            modifiers.Add(new ModifierContribution("armor-stealth-disadvantage", Advantage: AdvantageState.Disadvantage));
        }

        var effects = CharacterEffectRules.Derive(character, content);
        if (effects.HasDisadvantage("stealth") || effects.HasDisadvantage("skill:stealth") || effects.HasDisadvantage("skill:all"))
        {
            modifiers.Add(new ModifierContribution("effects-stealth-disadvantage", Advantage: AdvantageState.Disadvantage));
        }

        if (effects.HasAdvantage("stealth") || effects.HasAdvantage("skill:stealth") || effects.HasAdvantage("skill:all"))
        {
            modifiers.Add(new ModifierContribution("effects-stealth-advantage", Advantage: AdvantageState.Advantage));
        }

        return SkillRules.RollSkillCheck(checkContext, SkillIds.Stealth, HideDc, modifiers, rng, Ability.Dexterity);
    }

    /// <summary>
    /// Rolls a monster skill check using its structured skill bonuses.
    /// </summary>
    /// <param name="monster">Monster definition.</param>
    /// <param name="skillId">Skill id to roll.</param>
    /// <param name="dc">Target DC.</param>
    /// <param name="rng">Deterministic RNG state.</param>
    /// <returns>Check result.</returns>
    public static MonsterSkillCheckResult RollMonsterSkillCheck(
        MonsterDefinition monster,
        string skillId,
        int dc,
        RngState rng)
    {
        ArgumentNullException.ThrowIfNull(monster);
        var bonus = 0;
        foreach (var pair in monster.Skills)
        {
            if (string.Equals(pair.Key, skillId, StringComparison.OrdinalIgnoreCase))
            {
                bonus = pair.Value;
                break;
            }
        }

        if (bonus == 0)
        {
            var ability = string.Equals(skillId, SkillIds.Perception, StringComparison.OrdinalIgnoreCase)
                ? Ability.Wisdom
                : Ability.Dexterity;
            bonus = monster.AbilityScores.Modifier(ability);
        }

        var (roll, next) = rng.RollD20(AdvantageState.Normal, bonus);
        return new MonsterSkillCheckResult(roll.Total, dc, roll.Total >= dc, next);
    }

    /// <summary>
    /// Checks whether equipped armor or shields impose Stealth Disadvantage.
    /// </summary>
    /// <param name="character">Character to inspect.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>True when any equipped armor entry imposes Stealth Disadvantage.</returns>
    public static bool HasArmorStealthDisadvantage(Character character, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        foreach (var slot in new[] { EquipmentSlot.Armor, EquipmentSlot.OffHand })
        {
            foreach (var entry in InventoryRules.GetEquippedEntries(character.Inventory, slot))
            {
                if (!content.Items.TryGetValue(entry.ItemId, out var item))
                {
                    continue;
                }

                var armor = item.Mechanics?.Armor;
                if (armor?.StealthDisadvantage == true || item.Properties?.StealthDisadvantage == true)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Clears a combatant's persisted Hidden state and removes its Invisible effect.
    /// </summary>
    /// <param name="combat">Combat state.</param>
    /// <param name="creatureId">Combatant id.</param>
    /// <returns>Updated combat state.</returns>
    public static CombatState ClearCombatHidden(CombatState combat, Guid creatureId)
    {
        ArgumentNullException.ThrowIfNull(combat);
        var updated = combat.WithoutHiddenCreature(creatureId);
        if (updated.Combatants.TryGetValue(creatureId, out var combatant))
        {
            updated = updated.WithCombatant(RemoveHiddenEffect(combatant));
        }

        return updated;
    }

    /// <summary>
    /// Adds the Hidden Invisible active effect to a combatant.
    /// </summary>
    /// <param name="combatant">Combatant to update.</param>
    /// <returns>Updated combatant.</returns>
    public static CombatantState ApplyHiddenEffect(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        if (combatant.ActiveEffects.Any(effect => string.Equals(effect.Id, HiddenEffectId, StringComparison.OrdinalIgnoreCase)))
        {
            return combatant;
        }

        var effect = new ActiveEffect
        {
            Id = HiddenEffectId,
            SourceId = "hide",
            ConditionId = "invisible",
            Duration = new EffectDuration(Engine.Core.Domain.DurationType.UntilDispelled),
        };
        return combatant with { ActiveEffects = combatant.ActiveEffects.Append(effect).ToArray() };
    }

    /// <summary>
    /// Removes the Hidden Invisible active effect from a combatant.
    /// </summary>
    /// <param name="combatant">Combatant to update.</param>
    /// <returns>Updated combatant.</returns>
    public static CombatantState RemoveHiddenEffect(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        if (!combatant.ActiveEffects.Any(effect => string.Equals(effect.Id, HiddenEffectId, StringComparison.OrdinalIgnoreCase)))
        {
            return combatant;
        }

        return combatant with
        {
            ActiveEffects = combatant.ActiveEffects
                .Where(effect => !string.Equals(effect.Id, HiddenEffectId, StringComparison.OrdinalIgnoreCase))
                .ToArray(),
        };
    }

    /// <summary>
    /// Gets a character's passive Perception score as an observer.
    /// </summary>
    /// <param name="character">Observer character.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Passive Perception.</returns>
    public static int GetCharacterPassivePerception(Character character, GameContent content)
        => ExplorationRules.GetPassivePerception(character, content);

    /// <summary>
    /// Gets a monster's passive Perception score as an observer.
    /// </summary>
    /// <param name="monster">Observer monster definition.</param>
    /// <returns>Passive Perception.</returns>
    public static int GetMonsterPassivePerception(MonsterDefinition monster)
    {
        ArgumentNullException.ThrowIfNull(monster);
        return monster.Senses.PassivePerception;
    }

    /// <summary>
    /// Gets a combatant's passive Perception score.
    /// </summary>
    /// <param name="combatant">Observer combatant.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Passive Perception.</returns>
    public static int GetCombatantPassivePerception(CombatantState combatant, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        ArgumentNullException.ThrowIfNull(content);
        if (combatant.Character is not null)
        {
            return GetCharacterPassivePerception(combatant.Character, content);
        }

        if (!string.IsNullOrWhiteSpace(combatant.MonsterId) &&
            content.Monsters.TryGetValue(combatant.MonsterId, out var monster))
        {
            return GetMonsterPassivePerception(monster);
        }

        return 10;
    }

    /// <summary>
    /// Refreshes exploration hidden states after movement or state changes, clearing invalid hidden states.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <returns>Updated game state.</returns>
    public static GameState RefreshExplorationHidden(GameState state, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        if (state.Exploration is null)
        {
            return state;
        }

        var exploration = state.Exploration;
        if (exploration.HiddenStates.Count == 0)
        {
            return state;
        }

        if (string.IsNullOrWhiteSpace(exploration.SceneId) ||
            !content.Scenes.TryGetValue(exploration.SceneId, out var scene))
        {
            return state with { Exploration = exploration with { HiddenCreatures = new Dictionary<Guid, HiddenCreatureState>() } };
        }

        var hidden = new Dictionary<Guid, HiddenCreatureState>(exploration.HiddenStates);
        foreach (var pair in exploration.HiddenStates)
        {
            if (!state.Characters.ContainsKey(pair.Key) ||
                !exploration.Positions.TryGetValue(pair.Key, out var position))
            {
                hidden.Remove(pair.Key);
                continue;
            }

            if (!IsConcealedOrDark(scene, content, exploration.Doors, position) &&
                !HasAdjacentCover(scene, exploration.Doors, position))
            {
                hidden.Remove(pair.Key);
            }
        }

        return hidden.Count == exploration.HiddenStates.Count
            ? state
            : state with { Exploration = exploration with { HiddenCreatures = hidden } };
    }

    /// <summary>
    /// Refreshes combat hidden states after actions, movement, or observer changes.
    /// </summary>
    /// <param name="combat">Combat state.</param>
    /// <param name="scene">Optional active scene.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="exploration">Optional exploration runtime state for doors.</param>
    /// <returns>Updated combat state.</returns>
    public static CombatState RefreshCombatHidden(
        CombatState combat,
        SceneDefinition? scene,
        GameContent content,
        ExplorationState? exploration)
    {
        ArgumentNullException.ThrowIfNull(combat);
        ArgumentNullException.ThrowIfNull(content);
        if (combat.HiddenStates.Count == 0)
        {
            return combat;
        }

        var doors = exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>();
        var hidden = new Dictionary<Guid, HiddenCreatureState>(combat.HiddenStates);
        var updated = combat;
        foreach (var pair in combat.HiddenStates)
        {
            if (!combat.Combatants.TryGetValue(pair.Key, out var hider) || hider.IsDead || hider.Hp <= 0)
            {
                hidden.Remove(pair.Key);
                if (hider is not null)
                {
                    updated = updated.WithCombatant(RemoveHiddenEffect(hider));
                }

                continue;
            }

            var isConcealed = scene is not null && IsConcealedOrDark(scene, content, doors, hider.Position);
            var hasOpaqueCoverFromAll = scene is null ||
                !combat.Combatants.Values.Any(other =>
                    other.Id != hider.Id &&
                    !other.IsDead &&
                    other.Hp > 0 &&
                    !string.Equals(other.Team, hider.Team, StringComparison.OrdinalIgnoreCase) &&
                    ExplorationRules.HasLineOfSight(scene, doors, other.Position, hider.Position));
            if (!isConcealed && !hasOpaqueCoverFromAll)
            {
                hidden.Remove(pair.Key);
                updated = updated.WithCombatant(RemoveHiddenEffect(hider));
                continue;
            }

            var detectedPassively = combat.Combatants.Values.Any(other =>
                other.Id != hider.Id &&
                !other.IsDead &&
                other.Hp > 0 &&
                !string.Equals(other.Team, hider.Team, StringComparison.OrdinalIgnoreCase) &&
                GetCombatantPassivePerception(other, content) >= pair.Value.CheckTotal);
            if (detectedPassively)
            {
                hidden.Remove(pair.Key);
                updated = updated.WithCombatant(RemoveHiddenEffect(hider));
                continue;
            }

            var synced = ApplyHiddenEffect(hider);
            if (!ReferenceEquals(synced, hider))
            {
                updated = updated.WithCombatant(synced);
            }
        }

        return hidden.Count == combat.HiddenStates.Count
            ? updated
            : updated with { HiddenCreatures = hidden };
    }

    /// <summary>
    /// Determines individual surprise flags at combat start from visibility and Hidden state.
    /// </summary>
    /// <param name="state">Game state.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="scene">Active scene, or null when no spatial scene applies.</param>
    /// <param name="spawns">Monster spawns about to enter combat.</param>
    /// <returns>Surprise flags for player characters and monster spawns.</returns>
    public static SurpriseDetermination DetermineSurprise(
        GameState state,
        GameContent content,
        SceneDefinition? scene,
        IReadOnlyList<MonsterSpawn> spawns)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(spawns);
        var playerSurprised = new Dictionary<Guid, bool>();
        var monsterSurprised = new bool[spawns.Count];
        if (scene is null || spawns.Count == 0)
        {
            return new SurpriseDetermination(playerSurprised, monsterSurprised);
        }

        var doors = state.Exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>();
        foreach (var member in state.Party.Active)
        {
            if (!state.Characters.TryGetValue(member.CharacterId, out var character))
            {
                continue;
            }

            var position = state.Exploration is not null && state.Exploration.Positions.TryGetValue(member.CharacterId, out var located)
                ? located
                : default(GridPosition);
            var vision = ExplorationRules.GetCharacterVision(character, content);
            var passive = GetCharacterPassivePerception(character, content);
            var surprised = false;
            foreach (var spawn in spawns)
            {
                if (!content.Monsters.ContainsKey(spawn.MonsterId))
                {
                    continue;
                }

                if (!IsAwareOfCreature(scene, content, doors, position, vision, passive, spawn.Position, targetHidden: false))
                {
                    surprised = true;
                    break;
                }
            }

            playerSurprised[character.Id] = surprised;
        }

        for (var index = 0; index < spawns.Count; index++)
        {
            var spawn = spawns[index];
            if (!content.Monsters.TryGetValue(spawn.MonsterId, out var monster))
            {
                continue;
            }

            var vision = ExplorationRules.GetMonsterVision(monster);
            var passive = GetMonsterPassivePerception(monster);
            var surprised = false;
            foreach (var member in state.Party.Active)
            {
                if (!state.Characters.TryGetValue(member.CharacterId, out _))
                {
                    continue;
                }

                var position = state.Exploration is not null && state.Exploration.Positions.TryGetValue(member.CharacterId, out var located)
                    ? located
                    : default(GridPosition);
                var isHidden = state.Exploration is not null &&
                    state.Exploration.HiddenStates.ContainsKey(member.CharacterId);
                var hiddenCheck = isHidden
                    ? state.Exploration!.HiddenStates[member.CharacterId].CheckTotal
                    : (int?)null;
                if (!IsAwareOfCreature(scene, content, doors, spawn.Position, vision, passive, position, isHidden, hiddenCheck))
                {
                    surprised = true;
                    break;
                }
            }

            monsterSurprised[index] = surprised;
        }

        return new SurpriseDetermination(playerSurprised, monsterSurprised);
    }

    /// <summary>
    /// Determines whether an observer is aware of a creature for surprise and visibility purposes.
    /// </summary>
    /// <param name="scene">Scene definition.</param>
    /// <param name="content">Loaded content.</param>
    /// <param name="doors">Runtime door states.</param>
    /// <param name="observerPosition">Observer cell.</param>
    /// <param name="observerVision">Observer sense ranges.</param>
    /// <param name="observerPassivePerception">Observer Passive Perception.</param>
    /// <param name="targetPosition">Target cell.</param>
    /// <param name="targetHidden">Whether the target is Hidden.</param>
    /// <param name="hiddenCheckTotal">Target's hidden check total when hidden.</param>
    /// <param name="extraLights">Optional extra lights.</param>
    /// <returns>True when the observer can see or detect the target.</returns>
    public static bool IsAwareOfCreature(
        SceneDefinition scene,
        GameContent content,
        IReadOnlyDictionary<string, DoorRuntimeState> doors,
        GridPosition observerPosition,
        CreatureVision observerVision,
        int observerPassivePerception,
        GridPosition targetPosition,
        bool targetHidden,
        int? hiddenCheckTotal = null,
        IReadOnlyList<SceneLight>? extraLights = null)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(doors);
        if (targetHidden)
        {
            if (hiddenCheckTotal is { } dc && observerPassivePerception >= dc)
            {
                return true;
            }

            if (IsConcealedOrDark(scene, content, doors, targetPosition))
            {
                return false;
            }

            return ExplorationRules.HasLineOfSight(scene, doors, observerPosition, targetPosition);
        }

        return ExplorationRules.GetVisibility(scene, content, doors, observerPosition, targetPosition, observerVision, extraLights).CanSee;
    }
}

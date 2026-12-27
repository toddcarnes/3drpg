namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Xunit;

public sealed class OptionMechanicsTests
{
    private static readonly Lazy<GameContent> LazyContent = new(() =>
    {
        var fixture = new TestContentFixture();
        return new JsonContentLoader(fixture.ContentRoot).LoadAsync().GetAwaiter().GetResult();
    });

    private readonly TestCharacterFixture characterFixture = new();

    private static GameContent Content => LazyContent.Value;

    private static Character Configure(
        Character character,
        string? subclassId = null,
        Dictionary<string, string[]>? featureChoices = null,
        Dictionary<string, string[]>? subChoices = null,
        string[]? invocations = null)
    {
        var progression = character.Progression;
        if (!string.IsNullOrWhiteSpace(subclassId))
        {
            var subclasses = new Dictionary<string, string>(progression.SubclassByClass, StringComparer.OrdinalIgnoreCase)
            {
                [character.ClassId] = subclassId,
            };
            progression = progression with { SubclassByClass = subclasses };
        }

        if (featureChoices is not null)
        {
            var merged = new Dictionary<string, IReadOnlyList<string>>(progression.FeatureChoices, StringComparer.OrdinalIgnoreCase);
            foreach (var pair in featureChoices)
            {
                merged[pair.Key] = pair.Value;
            }

            progression = progression with { FeatureChoices = merged };
        }

        if (subChoices is not null)
        {
            var merged = new Dictionary<string, IReadOnlyList<string>>(progression.ChoiceSubSelections, StringComparer.OrdinalIgnoreCase);
            foreach (var pair in subChoices)
            {
                merged[pair.Key] = pair.Value;
            }

            progression = progression with { ChoiceSubSelections = merged };
        }

        var spellcasting = invocations is null
            ? character.Spellcasting
            : character.Spellcasting with { KnownInvocations = invocations };
        return character with { Progression = progression, Spellcasting = spellcasting };
    }

    private static Character EquipWeapon(Character character, string weaponId)
    {
        var inventory = InventoryRules.AddItem(character.Inventory, Content.Items, weaponId, 1).Inventory;
        inventory = InventoryRules.Equip(inventory, Content.Items, $"{weaponId}#1", EquipmentSlot.MainHand);
        return character with { Inventory = inventory };
    }

    private static GameState CreateGameState(params Character[] characters)
    {
        var members = characters.Select(c => new PartyMember(c.Id, c.OwnerId)).ToArray();
        var positions = characters.Select((c, index) => new { c.Id, Position = new GridPosition(index, 0) })
            .ToDictionary(pair => pair.Id, pair => pair.Position);
        return new GameState(
            Guid.NewGuid(),
            new Party(members, members),
            characters.ToDictionary(c => c.Id),
            GameClock.Zero,
            RngState.Create(42),
            CurrentSceneId: "test-scene",
            Exploration: new ExplorationState
            {
                SceneId = "test-scene",
                Positions = positions,
            });
    }

    private static CombatState CreateCombat(
        GameState state,
        Character[] players,
        (string MonsterId, GridPosition Position, int Hp)[] monsters,
        GridPosition[]? playerPositions = null)
    {
        var spawns = monsters.Select(m => new MonsterSpawn(m.MonsterId, m.Position, HpOverride: m.Hp)).ToArray();
        var start = CombatRules.StartCombat(state, Content, spawns);
        Assert.True(start.Success, start.Error);
        var combat = start.Combat;
        for (var i = 0; i < players.Length; i++)
        {
            var position = playerPositions is not null ? playerPositions[i] : new GridPosition(i, 0);
            combat = combat.WithCombatant(combat.Combatants[players[i].Id] with { Position = position });
        }

        var monsterIds = combat.Combatants.Values.Where(c => !c.IsPlayerCharacter).OrderBy(c => c.Position.X).ThenBy(c => c.Position.Y).Select(c => c.Id).ToArray();
        var order = players.Select(p => p.Id).Concat(monsterIds).ToArray();
        var allowances = order.Select((id, index) => new { id, Index = index })
            .ToDictionary(
                pair => pair.id,
                pair => pair.Index == 0 ? CombatantAllowances.ForTurn(30) : CombatantAllowances.None with { Reactions = 1 });
        return combat with
        {
            InitiativeOrder = order,
            CurrentTurnIndex = 0,
            Allowances = allowances,
            Phase = CombatPhase.Active,
        };
    }

    private static RngState FindSeed(
        CombatState combat,
        CombatAction action,
        Func<CombatResult, bool> predicate,
        int maxSeed = 400)
    {
        for (var seed = 1; seed <= maxSeed; seed++)
        {
            var result = CombatRules.Apply(combat, action, new CombatContext(Content), RngState.Create((ulong)seed));
            if (result.Success && predicate(result))
            {
                return RngState.Create((ulong)seed);
            }
        }

        throw new InvalidOperationException("Could not find deterministic combat seed satisfying predicate.");
    }

    [Fact]
    public async Task StructuredOptionMechanics_NoBaseDeferredTokensOrLegacyCompatibilityShims()
    {
        var content = Content;
        var deferred = new List<string>();
        var inspected = 0;
        foreach (var classDefinition in content.Classes.Values)
        {
            foreach (var set in classDefinition.ChoiceOptionSets ?? new Dictionary<string, IReadOnlyList<ChoiceOptionDefinition>>())
            {
                foreach (var option in set.Value)
                {
                    inspected++;
                    if (!string.IsNullOrWhiteSpace(option.DeferredMechanics))
                    {
                        deferred.Add($"{classDefinition.Id}/{option.Id}:deferredMechanics");
                    }

                    foreach (var effect in option.Effects ?? Array.Empty<string>())
                    {
                        if (effect.StartsWith("deferred:", StringComparison.OrdinalIgnoreCase))
                        {
                            deferred.Add($"{classDefinition.Id}/{option.Id}:{effect}");
                        }
                    }
                }
            }

            foreach (var feature in ProgressionRules.GetUnlockedFeatures(this.characterFixture.CreateCharacter(classDefinition.Id, 20), content).Select(u => u.Feature))
            {
                foreach (var spec in ChoiceRules.GetSpecs(feature.Mechanics))
                {
                    foreach (var option in spec.Options ?? Array.Empty<ChoiceOptionDefinition>())
                    {
                        inspected++;
                        if (!string.IsNullOrWhiteSpace(option.DeferredMechanics))
                        {
                            deferred.Add($"{classDefinition.Id}/{feature.Id}/{option.Id}:deferredMechanics");
                        }

                        foreach (var effect in option.Effects ?? Array.Empty<string>())
                        {
                            if (effect.StartsWith("deferred:", StringComparison.OrdinalIgnoreCase))
                            {
                                deferred.Add($"{classDefinition.Id}/{feature.Id}/{option.Id}:{effect}");
                            }
                        }
                    }
                }
            }
        }

        Assert.True(inspected > 20);
        Assert.Empty(deferred);
        var sorcerer = content.Classes["sorcerer"];
        Assert.NotNull(sorcerer.Resources);
        var sorcery = Assert.Single(sorcerer.Resources!, r => r.Id == "sorcery-points");
        Assert.Equal(2, sorcery.MaxByLevel![2]);
        Assert.Equal(20, sorcery.MaxByLevel![20]);
        var careful = sorcerer.ChoiceOptionSets!["metamagic"].Single(o => o.Id == "careful-spell");
        Assert.Equal("sorcery-points", careful.Mechanics!.Resource);
        Assert.Equal(1, careful.Mechanics.Cost);
        Assert.Equal("on-cast", careful.Mechanics.Activation);
        var warlock = content.Classes["warlock"];
        Assert.Single(warlock.ChoiceOptionSets!["eldritch-invocations"].Single(o => o.Id == "devouring-blade").Effects!);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task WarlockEffects_DeriveInvocationBonusesGrantsAndFreeCasts()
    {
        var content = Content;
        var warlock = this.characterFixture.CreateCharacter("warlock", 12);
        warlock = SpellRules.InitializeSpellcasting(
            warlock,
            content,
            "warlock",
            new[] { "eldritch-blast", "prestidigitation" },
            Array.Empty<string>());
        warlock = Configure(
            warlock,
            featureChoices: new Dictionary<string, string[]>
            {
            },
            subChoices: new Dictionary<string, string[]>
            {
                ["class:warlock:invocations:lessons-of-the-first-ones:9:feat"] = new[] { "alert" },
                ["class:warlock:invocations:agonizing-blast:0:cantrip"] = new[] { "eldritch-blast" },
                ["class:warlock:invocations:eldritch-spear:1:cantrip"] = new[] { "eldritch-blast" },
                ["class:warlock:invocations:repelling-blast:2:cantrip"] = new[] { "eldritch-blast" },
                ["class:warlock:invocations:pact-of-the-tome:6:cantrips"] = new[] { "fire-bolt", "guidance", "mending" },
                ["class:warlock:invocations:pact-of-the-tome:6:rituals"] = new[] { "comprehend-languages", "identify" },
            },
            invocations: new[]
            {
                "agonizing-blast",
                "eldritch-spear",
                "repelling-blast",
                "pact-of-the-blade",
                "thirsting-blade",
                "devouring-blade",
                "pact-of-the-tome",
                "gift-of-the-depths",
                "fiendish-vigor",
                "lessons-of-the-first-ones",
            });

        var effects = CharacterEffectRules.Derive(warlock, content);
        Assert.Contains(effects.SpellDamageBonuses, r => r.Scope == "spell" && r.Key == "eldritch-blast" && r.Ability == Ability.Charisma);
        Assert.Equal(360, effects.SpellRangeBonuses["eldritch-blast"]);
        Assert.True(effects.SpellPushesOnHit.TryGetValue("eldritch-blast", out var push));
        Assert.Equal(10, push!.DistanceFeet);
        Assert.Equal(Size.Large, push.MaxTargetSize);
        Assert.Equal(2, effects.PactWeaponExtraAttacks);
        Assert.True(effects.PactWeaponCharismaSubstitution);
        Assert.Contains("fire-bolt", effects.GrantedCantrips);
        Assert.Contains("guidance", effects.GrantedCantrips);
        Assert.Contains("comprehend-languages", effects.AlwaysPreparedSpells);
        Assert.Contains("identify", effects.AlwaysPreparedSpells);
        Assert.Contains("alert", effects.GrantedFeats);
        Assert.Contains(effects.FreeCastSpells, g => g.SpellId == "water-breathing" && g.Recharge == "long-rest");
        Assert.Contains("false-life", effects.MaximizeTempHpSpells);
        Assert.Contains("initiative-swap", effects.DeferredEffects);

        var castOptions = SpellRules.GetCastOptions(warlock, content, "eldritch-blast");
        Assert.True(castOptions.CanCast);
        Assert.Contains(castOptions.Options, o => o.Source.Kind == SpellCastSourceKind.Cantrip);
        var waterOptions = SpellRules.GetCastOptions(warlock, content, "water-breathing");
        Assert.Contains(waterOptions.Options, o => o.Source.Kind == SpellCastSourceKind.FreeCast && o.Source.SourceId == "spell:water-breathing");
        var falseLifeOptions = SpellRules.GetCastOptions(warlock, content, "false-life");
        Assert.Contains(falseLifeOptions.Options, o => o.Source.Kind == SpellCastSourceKind.Innate);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task PactOfTheBlade_BondsWeaponUsesCharismaAndGrantsExtraAttacksWithSmite()
    {
        var content = Content;
        var warlock = this.characterFixture.CreateCharacter(
            "warlock",
            5,
            new AbilityScores(8, 12, 14, 10, 10, 18));
        warlock = SpellRules.InitializeSpellcasting(warlock, content, "warlock", new[] { "eldritch-blast" }, Array.Empty<string>());
        warlock = Configure(warlock, invocations: new[] { "pact-of-the-blade", "thirsting-blade", "eldritch-smite" });
        warlock = EquipWeapon(warlock, "mace");
        Assert.True(OptionMechanicsRules.TryConfigurePactWeapon(warlock, content, "mace", null, out warlock, out var bondError), bondError);

        var sheet = CharacterSheet.FromCharacter(warlock, content);
        var maceAttack = Assert.Single(sheet.WeaponAttacks, a => a.ItemId == "mace");
        Assert.Equal(ProficiencyBonus.ForLevel(5) + 4, maceAttack.AttackBonus);
        Assert.Contains("+4", maceAttack.DamageSummary);

        var state = CreateGameState(warlock);
        var combat = CreateCombat(state, new[] { warlock }, new[] { ("goblin-warrior", new GridPosition(1, 0), 100) });
        var goblinId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var slotsBefore = combat.Combatants[warlock.Id].Character!.Spellcasting.SlotsRemaining.Values.Sum();
        var action = new CombatAction(CombatActionKind.Attack, warlock.Id, TargetId: goblinId, OnHitOptions: new[] { "eldritch-smite" }, OptionDamageType: "psychic");
        var seed = FindSeed(combat, action, r => r.Events!.Any(e => e.Kind == "attack_roll" && e.Message is "hit" or "critical"));
        var hit = CombatRules.Apply(combat, action, new CombatContext(content), seed);
        Assert.True(hit.Success, hit.Error);
        Assert.Contains(hit.Events!, e => e.Kind == "option_damage" && e.Message!.StartsWith("eldritch-smite:", StringComparison.Ordinal));
        Assert.Equal(slotsBefore - 1, hit.State.Combatants[warlock.Id].Character!.Spellcasting.SlotsRemaining.Values.Sum());
        Assert.Contains(hit.State.Combatants[goblinId].ActiveEffects, e => e.ConditionId == "prone");
        Assert.Equal(1, hit.State.Combatants[warlock.Id].ExtraAttacksRemaining);
        Assert.Equal(0, hit.State.Allowances[warlock.Id].Actions);
        Assert.Equal("eldritch-smite", Assert.Single(hit.State.Combatants[warlock.Id].UsedTurnOptions));

        var second = CombatRules.Apply(
            hit.State,
            new CombatAction(CombatActionKind.Attack, warlock.Id, TargetId: goblinId),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(second.Success, second.Error);
        Assert.Equal(0, second.State.Combatants[warlock.Id].ExtraAttacksRemaining);
        Assert.Equal(0, second.State.Allowances[warlock.Id].Actions);
        var third = CombatRules.Apply(
            second.State,
            new CombatAction(CombatActionKind.Attack, warlock.Id, TargetId: goblinId),
            new CombatContext(content),
            RngState.Create(1));
        Assert.False(third.Success);
        Assert.Contains("No Action", third.Error!, StringComparison.OrdinalIgnoreCase);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task EldritchBlastInvocations_IncreaseRangeBonusDamageAndPushTarget()
    {
        var content = Content;
        Character CreateBlaster(bool withInvocations)
        {
            var warlock = this.characterFixture.CreateCharacter(
                "warlock",
                5,
                new AbilityScores(8, 14, 14, 10, 10, 18));
            warlock = SpellRules.InitializeSpellcasting(warlock, content, "warlock", new[] { "eldritch-blast" }, Array.Empty<string>());
            if (withInvocations)
            {
                warlock = Configure(
                    warlock,
                    subChoices: new Dictionary<string, string[]>
                    {
                        ["class:warlock:invocations:agonizing-blast:0:cantrip"] = new[] { "eldritch-blast" },
                        ["class:warlock:invocations:eldritch-spear:1:cantrip"] = new[] { "eldritch-blast" },
                        ["class:warlock:invocations:repelling-blast:2:cantrip"] = new[] { "eldritch-blast" },
                    },
                    invocations: new[] { "agonizing-blast", "eldritch-spear", "repelling-blast" });
            }

            return warlock;
        }

        var blaster = CreateBlaster(true);
        var plain = CreateBlaster(false);
        var blasterState = CreateGameState(blaster);
        var blasterCombat = CreateCombat(blasterState, new[] { blaster }, new[] { ("goblin-warrior", new GridPosition(32, 0), 100) });
        var goblinId = blasterCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var plainState = CreateGameState(plain);
        var plainCombat = CreateCombat(plainState, new[] { plain }, new[] { ("goblin-warrior", new GridPosition(32, 0), 100) });
        var plainGoblinId = plainCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;

        // Base eldritch blast range is 120 ft; 160 ft is only legal with Eldritch Spear (Warlock 5 => +150 ft).
        var action = new CombatAction(CombatActionKind.CastSpell, blaster.Id, TargetId: goblinId, SpellId: "eldritch-blast");
        var plainAction = new CombatAction(CombatActionKind.CastSpell, plain.Id, TargetId: plainGoblinId, SpellId: "eldritch-blast");
        var plainRange = CombatRules.Apply(plainCombat, plainAction, new CombatContext(content), RngState.Create(1));
        Assert.False(plainRange.Success);
        Assert.Contains("out of range", plainRange.Error!, StringComparison.OrdinalIgnoreCase);

        var seed = FindSeed(blasterCombat, action, r => r.Events!.Any(e => e.Kind == "damage"));
        var withInvocations = CombatRules.Apply(blasterCombat, action, new CombatContext(content), seed);
        Assert.True(withInvocations.Success, withInvocations.Error);
        var plainHit = CombatRules.Apply(plainCombat, plainAction, new CombatContext(content), seed);
        Assert.False(plainHit.Success);
        // Compare damage at legal range: move both targets to 10 ft and retry with same seed.
        var blasterClose = CreateCombat(blasterState, new[] { blaster }, new[] { ("goblin-warrior", new GridPosition(2, 0), 100) });
        var plainClose = CreateCombat(plainState, new[] { plain }, new[] { ("goblin-warrior", new GridPosition(2, 0), 100) });
        var closeBlasterId = blasterClose.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var closePlainId = plainClose.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var closeAction = new CombatAction(CombatActionKind.CastSpell, blaster.Id, TargetId: closeBlasterId, SpellId: "eldritch-blast");
        var closePlainAction = new CombatAction(CombatActionKind.CastSpell, plain.Id, TargetId: closePlainId, SpellId: "eldritch-blast");
        var closeSeed = FindSeed(blasterClose, closeAction, r => r.Events!.Any(e => e.Kind == "damage"));
        var boosted = CombatRules.Apply(blasterClose, closeAction, new CombatContext(content), closeSeed);
        var baseline = CombatRules.Apply(plainClose, closePlainAction, new CombatContext(content), closeSeed);
        Assert.True(boosted.Success, boosted.Error);
        Assert.True(baseline.Success, baseline.Error);
        var boostedDamage = boosted.Events!.Where(e => e.Kind == "damage").Sum(e => e.Amount ?? 0);
        var baselineDamage = baseline.Events!.Where(e => e.Kind == "damage").Sum(e => e.Amount ?? 0);
        Assert.Equal(baselineDamage + 4, boostedDamage);
        Assert.Equal(new GridPosition(4, 0), boosted.State.Combatants[closeBlasterId].Position);
        Assert.Contains(boosted.Events!, e => e.Kind == "forced_move" && e.Amount == 10);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task SorcererMetamagic_SpendsSorceryPointsAndAppliesCastModifiers()
    {
        var content = Content;
        var sorcerer = this.characterFixture.CreateCharacter(
            "sorcerer",
            5,
            new AbilityScores(8, 14, 14, 10, 10, 18));
        var spells = SpellRules.GetSpellList(sorcerer, content, "sorcerer");
        sorcerer = SpellRules.InitializeSpellcasting(
            sorcerer,
            content,
            "sorcerer",
            new[] { "fire-bolt", "shocking-grasp" },
            new[] { "fireball", "web", "hold-person", "burning-hands" });
        sorcerer = sorcerer with { Inventory = InventoryRules.AddItem(sorcerer.Inventory, content.Items, "component-pouch").Inventory };
        sorcerer = Configure(
            sorcerer,
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:sorcerer:metamagic-2"] = new[]
                {
                    "careful-spell", "distant-spell", "empowered-spell", "extended-spell", "heightened-spell",
                    "quickened-spell", "seeking-spell", "subtle-spell", "transmuted-spell", "twinned-spell",
                },
            });
        var resource = Assert.Single(ProgressionRules.GetFeatureResourceStates(sorcerer, content), r => r.FeatureId == "sorcery-points");
        Assert.Equal(5, resource.MaxUses);
        Assert.Equal(5, resource.RemainingUses);

        // Quickened Spell: Action -> Bonus Action, cost 2 SP.
        var state = CreateGameState(sorcerer);
        var combat = CreateCombat(state, new[] { sorcerer }, new[] { ("goblin-warrior", new GridPosition(2, 0), 100) });
        var goblinId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var quickened = CombatRules.Apply(
            combat,
            new CombatAction(
                CombatActionKind.CastSpell,
                sorcerer.Id,
                SpellId: "fireball",
                Origin: new GridPosition(2, 0),
                MetamagicOptions: new[] { "quickened-spell" }),
            new CombatContext(content),
            RngState.Create(7));
        Assert.True(quickened.Success, quickened.Error);
        Assert.Equal(1, quickened.State.Allowances[sorcerer.Id].Actions);
        Assert.Equal(0, quickened.State.Allowances[sorcerer.Id].BonusActions);
        var quickenedChar = quickened.State.Combatants[sorcerer.Id].Character!;
        var quickenedPoints = ProgressionRules.GetFeatureResourceStates(quickenedChar, content).Single(r => r.FeatureId == "sorcery-points");
        Assert.Equal(3, quickenedPoints.RemainingUses);
        Assert.Contains(quickened.Events!, e => e.Kind == "metamagic_applied" && e.Message!.Contains("quickened-spell", StringComparison.Ordinal));

        // Careful Spell protects an ally in the area even if the save would fail.
        var ally = this.characterFixture.CreateLevelOne("fighter", name: "Ally");
        var carefulState = CreateGameState(sorcerer, ally);
        var carefulCombat = CreateCombat(
            carefulState,
            new[] { sorcerer, ally },
            new[] { ("goblin-warrior", new GridPosition(2, 0), 100) },
            new[] { new GridPosition(0, 0), new GridPosition(1, 0) });
        var carefulGoblinId = carefulCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var careful = CombatRules.Apply(
            carefulCombat,
            new CombatAction(
                CombatActionKind.CastSpell,
                sorcerer.Id,
                SpellId: "fireball",
                Origin: new GridPosition(1, 0),
                MetamagicOptions: new[] { "careful-spell" }),
            new CombatContext(content),
            RngState.Create(3));
        Assert.True(careful.Success, careful.Error);
        Assert.Equal(ally.MaxHp, careful.State.Combatants[ally.Id].Hp);
        Assert.Contains(careful.Events!, e => e.Kind == "saving_throw" && e.ActorId == ally.Id && e.Message == "protected");
        Assert.True(careful.State.Combatants[carefulGoblinId].Hp < 100);

        // Transmuted Spell changes Fireball damage to Cold, cost 1 SP.
        var transmutedCombat = CreateCombat(state, new[] { sorcerer }, new[] { ("goblin-warrior", new GridPosition(2, 0), 100) });
        var transmutedGoblin = transmutedCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var transmuted = CombatRules.Apply(
            transmutedCombat,
            new CombatAction(
                CombatActionKind.CastSpell,
                sorcerer.Id,
                SpellId: "fireball",
                Origin: new GridPosition(2, 0),
                MetamagicOptions: new[] { "transmuted-spell" },
                MetamagicDamageType: "cold"),
            new CombatContext(content),
            RngState.Create(5));
        Assert.True(transmuted.Success, transmuted.Error);
        Assert.Contains(transmuted.Events!, e => e.Kind == "damage" && e.Message == "Cold");
        Assert.Equal(4, ProgressionRules.GetFeatureResourceStates(transmuted.State.Combatants[sorcerer.Id].Character!, content).Single(r => r.FeatureId == "sorcery-points").RemainingUses);

        // Distant Spell doubles Hold Person range from 60 ft to 120 ft (target at 90 ft).
        var distantCombat = CreateCombat(state, new[] { sorcerer }, new[] { ("goblin-warrior", new GridPosition(18, 0), 100) });
        var distantGoblin = distantCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var withoutDistant = CombatRules.Apply(
            distantCombat,
            new CombatAction(CombatActionKind.CastSpell, sorcerer.Id, SpellId: "hold-person", TargetId: distantGoblin),
            new CombatContext(content),
            RngState.Create(2));
        Assert.False(withoutDistant.Success);
        var distant = CombatRules.Apply(
            distantCombat,
            new CombatAction(
                CombatActionKind.CastSpell,
                sorcerer.Id,
                SpellId: "hold-person",
                TargetId: distantGoblin,
                MetamagicOptions: new[] { "distant-spell" }),
            new CombatContext(content),
            RngState.Create(2));
        Assert.True(distant.Success, distant.Error);

        // Extended Spell doubles Web duration and grants Advantage on concentration saves.
        var extended = CombatRules.Apply(
            combat,
            new CombatAction(
                CombatActionKind.CastSpell,
                sorcerer.Id,
                SpellId: "web",
                Origin: new GridPosition(2, 0),
                MetamagicOptions: new[] { "extended-spell" }),
            new CombatContext(content),
            RngState.Create(9));
        Assert.True(extended.Success, extended.Error);
        var extendedCasting = extended.State.Combatants[sorcerer.Id].Character!.Spellcasting;
        Assert.True(extendedCasting.ActiveConcentrationAdvantage);
        Assert.Equal(Engine.Core.Domain.DurationType.Hours, extendedCasting.ActiveConcentrationDuration!.Type);
        Assert.Equal(2, extendedCasting.ActiveConcentrationDuration.Value);

        // Twinned Spell increases effective scaling level by 1 without consuming an extra slot.
        var twinnedCombat = CreateCombat(state, new[] { sorcerer }, new[] { ("goblin-warrior", new GridPosition(2, 0), 100) });
        var twinned = CombatRules.Apply(
            twinnedCombat,
            new CombatAction(
                CombatActionKind.CastSpell,
                sorcerer.Id,
                SpellId: "fireball",
                Origin: new GridPosition(2, 0),
                MetamagicOptions: new[] { "twinned-spell" }),
            new CombatContext(content),
            RngState.Create(11));
        Assert.True(twinned.Success, twinned.Error);
        Assert.Contains(twinned.Events!, e => e.Kind == "spell_cast" && e.Amount == 4);
        Assert.Equal(1, twinned.State.Combatants[sorcerer.Id].Character!.Spellcasting.SlotsRemaining[3]);

        // Subtle Spell bypasses verbal/somatic/material components for non-costed spells.
        var subtleOptions = SpellRules.GetCastOptions(
            sorcerer,
            content,
            "burning-hands",
            new SpellCastEnvironment(CanSpeak: false, FreeHands: 0, HasSpellFocus: false, Subtle: true));
        Assert.True(subtleOptions.CanCast);
        var nonSubtleOptions = SpellRules.GetCastOptions(
            sorcerer,
            content,
            "burning-hands",
            new SpellCastEnvironment(CanSpeak: false, FreeHands: 0, HasSpellFocus: false, Subtle: false));
        Assert.False(nonSubtleOptions.CanCast);

        // Empowered, Heightened, and Seeking all validate, spend points, and resolve their trigger paths.
        var empoweredCombat = CreateCombat(state, new[] { sorcerer }, new[] { ("goblin-warrior", new GridPosition(2, 0), 100) });
        var empowered = CombatRules.Apply(
            empoweredCombat,
            new CombatAction(
                CombatActionKind.CastSpell,
                sorcerer.Id,
                SpellId: "fireball",
                Origin: new GridPosition(2, 0),
                MetamagicOptions: new[] { "empowered-spell" }),
            new CombatContext(content),
            RngState.Create(13));
        Assert.True(empowered.Success, empowered.Error);
        Assert.Equal(4, ProgressionRules.GetFeatureResourceStates(empowered.State.Combatants[sorcerer.Id].Character!, content).Single(r => r.FeatureId == "sorcery-points").RemainingUses);

        var heightenedCombat = CreateCombat(state, new[] { sorcerer }, new[] { ("goblin-warrior", new GridPosition(2, 0), 100) });
        var heightenedGoblin = heightenedCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var heightened = CombatRules.Apply(
            heightenedCombat,
            new CombatAction(
                CombatActionKind.CastSpell,
                sorcerer.Id,
                SpellId: "fireball",
                Origin: new GridPosition(2, 0),
                MetamagicOptions: new[] { "heightened-spell" },
                MetamagicTargetId: heightenedGoblin),
            new CombatContext(content),
            RngState.Create(17));
        Assert.True(heightened.Success, heightened.Error);
        Assert.Equal(3, ProgressionRules.GetFeatureResourceStates(heightened.State.Combatants[sorcerer.Id].Character!, content).Single(r => r.FeatureId == "sorcery-points").RemainingUses);

        var seekingCombat = CreateCombat(state, new[] { sorcerer }, new[] { ("goblin-warrior", new GridPosition(2, 0), 100) });
        var seekingGoblin = seekingCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var sawSeekingReroll = false;
        for (var seed = 1; seed <= 120 && !sawSeekingReroll; seed++)
        {
            var seeking = CombatRules.Apply(
                seekingCombat,
                new CombatAction(
                    CombatActionKind.CastSpell,
                    sorcerer.Id,
                    SpellId: "fire-bolt",
                    TargetId: seekingGoblin,
                    MetamagicOptions: new[] { "seeking-spell" }),
                new CombatContext(content),
                RngState.Create((ulong)seed));
            if (seeking.Success &&
                seeking.Events!.Any(e => e.Kind == "spell_attack_roll" && e.Message == "miss"))
            {
                Assert.Contains(seeking.Events!, e => e.Kind == "spell_attack_reroll");
                Assert.Equal(4, ProgressionRules.GetFeatureResourceStates(seeking.State.Combatants[sorcerer.Id].Character!, content).Single(r => r.FeatureId == "sorcery-points").RemainingUses);
                sawSeekingReroll = true;
            }
        }

        Assert.True(sawSeekingReroll);

        // Sorcery Points recharge only on a Long Rest.
        var spentSorcerer = ProgressionRules.UseFeatureResource(sorcerer, content, "sorcery-points").Character;
        var afterShort = ProgressionRules.RestoreFeatureResources(spentSorcerer, content, ProgressionRestKind.ShortRest).Character;
        var afterLong = ProgressionRules.RestoreFeatureResources(spentSorcerer, content, ProgressionRestKind.LongRest).Character;
        Assert.Equal(4, ProgressionRules.GetFeatureResourceStates(afterShort, content).Single(r => r.FeatureId == "sorcery-points").RemainingUses);
        Assert.Equal(5, ProgressionRules.GetFeatureResourceStates(afterLong, content).Single(r => r.FeatureId == "sorcery-points").RemainingUses);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task ArcaneFreeCastsAndSpellMastery_ConsumeAndRecoverOnRest()
    {
        var content = Content;

        // Wizard Spell Mastery: at-will casting at lowest level and Long Rest swap.
        var wizard = this.characterFixture.CreateCharacter("wizard", 18);
        wizard = wizard with { Inventory = InventoryRules.AddItem(wizard.Inventory, content.Items, "component-pouch").Inventory };
        var wizardBook = SpellRules.GetSpellList(wizard, content, "wizard").Where(s => s.Level is 1 or 2).OrderBy(s => s.Id, StringComparer.Ordinal).Select(s => s.Id).ToArray();
        wizard = wizard with
        {
            Spellcasting = wizard.Spellcasting with
            {
                Spellbook = wizardBook,
                PreparedSpells = new[] { "magic-missile", "shield" },
                SlotsRemaining = new Dictionary<int, int> { [1] = 4, [2] = 3 },
            },
        };
        wizard = Configure(
            wizard,
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:wizard:spell-mastery-18:level-1"] = new[] { "magic-missile" },
                ["class:wizard:spell-mastery-18:level-2"] = new[] { "web" },
            });
        var wizardOptions = SpellRules.GetCastOptions(wizard, content, "magic-missile");
        Assert.Contains(wizardOptions.Options, o => o.Source.Kind == SpellCastSourceKind.AtWill);
        var atWill = SpellRules.CastSpell(wizard, content, "magic-missile", new SpellCastSource(SpellCastSourceKind.AtWill));
        Assert.Equal(4, atWill.Character.Spellcasting.SlotsRemaining[1]);
        Assert.Contains(SpellRules.GetCastOptions(atWill.Character, content, "web").Options, o => o.Source.Kind == SpellCastSourceKind.AtWill);
        Assert.True(
            OptionMechanicsRules.ValidateAndApplyRestSwaps(
                wizard,
                content,
                ProgressionRestKind.LongRest,
                new Dictionary<string, IReadOnlyList<string>> { ["class:wizard:spell-mastery-18:level-1"] = new[] { "burning-hands" } },
                out var swappedWizard,
                out var wizardSwapErrors,
                out _),
            string.Join(" ", wizardSwapErrors));
        Assert.Contains(SpellRules.GetCastOptions(swappedWizard, content, "burning-hands").Options, o => o.Source.Kind == SpellCastSourceKind.AtWill);
        Assert.DoesNotContain(SpellRules.GetCastOptions(swappedWizard, content, "magic-missile").Options, o => o.Source.Kind == SpellCastSourceKind.AtWill);

        // Wizard Signature Spells: each spell is a free cast once per Short or Long Rest.
        var signature = this.characterFixture.CreateCharacter("wizard", 20);
        signature = signature with { Inventory = InventoryRules.AddItem(signature.Inventory, content.Items, "component-pouch").Inventory };
        signature = signature with
        {
            Spellcasting = signature.Spellcasting with
            {
                Spellbook = new[] { "fireball", "counterspell", "magic-missile" },
                PreparedSpells = new[] { "magic-missile" },
                SlotsRemaining = new Dictionary<int, int> { [3] = 3 },
            },
        };
        signature = Configure(
            signature,
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:wizard:signature-spells-20"] = new[] { "fireball", "counterspell" },
            });
        var fireballOptions = SpellRules.GetCastOptions(signature, content, "fireball");
        var freeCast = Assert.Single(fireballOptions.Options, o => o.Source.Kind == SpellCastSourceKind.FreeCast);
        Assert.Equal("spell:fireball", freeCast.Source.SourceId);
        var castFireball = SpellRules.CastSpell(signature, content, "fireball", freeCast.Source);
        Assert.Equal(0, castFireball.Character.Spellcasting.FreeCastUses!["spell:fireball"]);
        Assert.Equal(3, castFireball.Character.Spellcasting.SlotsRemaining[3]);
        var shortRest = SpellRules.RecoverSlots(castFireball.Character, content, ProgressionRestKind.ShortRest);
        Assert.Equal(1, shortRest.Spellcasting.FreeCastUses!["spell:fireball"]);

        // Warlock Mystic Arcanum: once per Long Rest free cast only restored by a Long Rest.
        var warlock = this.characterFixture.CreateCharacter("warlock", 11);
        var arcanumSpell = SpellRules.GetSpellList(warlock, content, "warlock").First(s => s.Level == 6).Id;
        warlock = Configure(
            warlock,
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:warlock:mystic-arcanum-level-6-spell-11"] = new[] { arcanumSpell },
            });
        warlock = warlock with
        {
            Spellcasting = warlock.Spellcasting with { SlotsRemaining = new Dictionary<int, int> { [5] = 2 } },
        };
        var arcanumOptions = SpellRules.GetCastOptions(warlock, content, arcanumSpell);
        var arcanumSource = Assert.Single(arcanumOptions.Options, o => o.Source.Kind == SpellCastSourceKind.FreeCast).Source;
        var arcanumCast = SpellRules.CastSpell(warlock, content, arcanumSpell, arcanumSource);
        Assert.Equal(0, arcanumCast.Character.Spellcasting.FreeCastUses![$"spell:{arcanumSpell}"]);
        var arcanumShort = SpellRules.RecoverSlots(arcanumCast.Character, content, ProgressionRestKind.ShortRest);
        Assert.Equal(0, arcanumShort.Spellcasting.FreeCastUses![$"spell:{arcanumSpell}"]);
        var arcanumLong = SpellRules.RecoverSlots(arcanumCast.Character, content, ProgressionRestKind.LongRest);
        Assert.Equal(1, arcanumLong.Spellcasting.FreeCastUses![$"spell:{arcanumSpell}"]);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task ConditionalClassOptions_BonusesDeriveAndCombatPathsExecute()
    {
        var content = Content;

        // Cleric Thaumaturge + Divine Strike (upgraded at 14).
        var cleric = this.characterFixture.CreateCharacter("cleric", 7);
        cleric = cleric with
        {
            Spellcasting = SpellcastingState.Empty with { Cantrips = new[] { "sacred-flame" } },
        };
        cleric = Configure(
            cleric,
            subclassId: "life-domain",
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:cleric:divine-order-1"] = new[] { "thaumaturge" },
                ["class:cleric:blessed-strikes-7"] = new[] { "divine-strike" },
            },
            subChoices: new Dictionary<string, string[]>
            {
                ["class:cleric:divine-order-1:thaumaturge:0:cantrip"] = new[] { "guidance" },
            });
        var clericEffects = CharacterEffectRules.Derive(cleric, content);
        Assert.Contains("guidance", clericEffects.GrantedCantrips);
        Assert.Equal(Math.Max(1, cleric.AbilityScores.Modifier(Ability.Wisdom)), clericEffects.SkillBonuses["arcana"]);
        Assert.Equal(Math.Max(1, cleric.AbilityScores.Modifier(Ability.Wisdom)), clericEffects.SkillBonuses["religion"]);
        Assert.Contains(CharacterEffectRules.GetCheckModifiers(cleric, content, "religion"), m => m.Bonus > 0);
        var divineRule = Assert.Single(clericEffects.WeaponHitBonuses, r => r.Id == "divine-strike");
        Assert.Equal("1d8", divineRule.Dice);
        Assert.Equal(0, OptionMechanicsRules.GetSpellDamageBonus(cleric, clericEffects, content.Spells["sacred-flame"], DamageType.Radiant, content));
        var improvedCleric = this.characterFixture.CreateCharacter("cleric", 14);
        improvedCleric = Configure(
            improvedCleric,
            subclassId: "life-domain",
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:cleric:divine-order-1"] = new[] { "thaumaturge" },
                ["class:cleric:blessed-strikes-7"] = new[] { "potent-spellcasting" },
            });
        var potentClericEffects = CharacterEffectRules.Derive(improvedCleric, content);
        Assert.Equal(
            improvedCleric.AbilityScores.Modifier(Ability.Wisdom),
            OptionMechanicsRules.GetSpellDamageBonus(improvedCleric, potentClericEffects, content.Spells["sacred-flame"], DamageType.Radiant, content));
        Assert.Equal(2, potentClericEffects.CantripDamageTempHpBonus["cleric"]);

        // Druid Magician + Primal Strike/Elemental Fury upgrade.
        var druid = this.characterFixture.CreateCharacter("druid", 7);
        druid = Configure(
            druid,
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:druid:primal-order-1"] = new[] { "magician" },
                ["class:druid:elemental-fury-7"] = new[] { "primal-strike" },
            },
            subChoices: new Dictionary<string, string[]>
            {
                ["class:druid:primal-order-1:magician:0:cantrip"] = new[] { "druidcraft" },
            });
        var druidEffects = CharacterEffectRules.Derive(druid, content);
        Assert.Contains("druidcraft", druidEffects.GrantedCantrips);
        Assert.Contains(CharacterEffectRules.GetCheckModifiers(druid, content, "nature"), m => m.Bonus > 0);
        Assert.Equal("1d8", Assert.Single(druidEffects.WeaponHitBonuses, r => r.Id == "primal-strike").Dice);
        var improvedDruid = this.characterFixture.CreateCharacter("druid", 15);
        improvedDruid = Configure(
            improvedDruid,
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:druid:primal-order-1"] = new[] { "magician" },
                ["class:druid:elemental-fury-7"] = new[] { "primal-strike" },
            });
        var improvedDruidEffects = CharacterEffectRules.Derive(improvedDruid, content);
        Assert.Equal("2d8", Assert.Single(improvedDruidEffects.WeaponHitBonuses, r => r.Id == "primal-strike").Dice);
        Assert.Equal(300, improvedDruidEffects.CantripClassRangedRangeBonuses["druid"]);

        // Hunter options: rest swap from Colossus Slayer/Escape the Horde to Horde Breaker/Multiattack Defense.
        var ranger = this.characterFixture.CreateCharacter("ranger", 7);
        ranger = EquipWeapon(ranger, "longsword");
        ranger = Configure(
            ranger,
            subclassId: "hunter",
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:ranger:hunters-prey"] = new[] { "colossus-slayer" },
                ["class:ranger:defensive-tactics"] = new[] { "escape-the-horde" },
            });
        var rangerEffects = CharacterEffectRules.Derive(ranger, content);
        Assert.Equal("colossus-slayer", Assert.Single(rangerEffects.WeaponHitBonuses, r => r.Id == "colossus-slayer").Id);
        Assert.True(rangerEffects.OpportunityAttackDisadvantage);
        Assert.False(rangerEffects.AllowsHordeBreaker);
        Assert.True(
            OptionMechanicsRules.ValidateAndApplyRestSwaps(
                ranger,
                content,
                ProgressionRestKind.ShortRest,
                new Dictionary<string, IReadOnlyList<string>>
                {
                    ["class:ranger:hunters-prey"] = new[] { "horde-breaker" },
                    ["class:ranger:defensive-tactics"] = new[] { "multiattack-defense" },
                },
                out var swappedRanger,
                out var rangerSwapErrors,
                out _),
            string.Join(" ", rangerSwapErrors));
        var swappedEffects = CharacterEffectRules.Derive(swappedRanger, content);
        Assert.True(swappedEffects.AllowsHordeBreaker);
        Assert.True(swappedEffects.MultiattackDefense);
        Assert.False(swappedEffects.OpportunityAttackDisadvantage);

        // Colossus Slayer adds 1d8 once per turn on a weapon hit against a damaged target.
        var colossusState = CreateGameState(ranger);
        var colossusCombat = CreateCombat(colossusState, new[] { ranger }, new[] { ("goblin-warrior", new GridPosition(1, 0), 100) });
        var colossusGoblin = colossusCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var colossusAction = new CombatAction(CombatActionKind.Attack, ranger.Id, TargetId: colossusGoblin, OptionDamageType: "slashing");
        var colossusSeed = FindSeed(colossusCombat, colossusAction, r => r.Events!.Any(e => e.Kind == "attack_roll" && e.Message is "hit" or "critical"));
        var colossusHit = CombatRules.Apply(colossusCombat, colossusAction, new CombatContext(content), colossusSeed);
        Assert.True(colossusHit.Success, colossusHit.Error);
        Assert.Contains(colossusHit.Events!, e => e.Kind == "option_damage" && e.Message!.StartsWith("colossus-slayer:", StringComparison.Ordinal));
        // Horde Breaker: attack one goblin and make a free follow-up attack against an adjacent second goblin.
        var hordeState = CreateGameState(swappedRanger);
        var hordeCombat = CreateCombat(
            hordeState,
            new[] { swappedRanger },
            new[] { ("goblin-warrior", new GridPosition(1, 0), 100), ("goblin-warrior", new GridPosition(1, 1), 100) });
        var firstGoblin = hordeCombat.Combatants.Values.Where(c => !c.IsPlayerCharacter).OrderBy(c => c.Position.X).ThenBy(c => c.Position.Y).First().Id;
        var hordeAction = new CombatAction(CombatActionKind.Attack, swappedRanger.Id, TargetId: firstGoblin);
        var hordeSeed = FindSeed(hordeCombat, hordeAction, r => r.Events!.Any(e => e.Kind == "horde_breaker"));
        var hordeResult = CombatRules.Apply(hordeCombat, hordeAction, new CombatContext(content), hordeSeed);
        Assert.True(hordeResult.Success, hordeResult.Error);
        Assert.Contains(hordeResult.Events!, e => e.Kind == "horde_breaker");
        Assert.Equal(2, hordeResult.Events!.Count(e => e.Kind == "attack_roll"));
        Assert.Equal(0, hordeResult.State.Allowances[swappedRanger.Id].Actions);

        // Divine Strike adds 1d8 radiant damage once per turn on a weapon hit.
        var strikeCleric = EquipWeapon(cleric, "mace");
        var strikeState = CreateGameState(strikeCleric);
        var strikeCombat = CreateCombat(strikeState, new[] { strikeCleric }, new[] { ("goblin-warrior", new GridPosition(1, 0), 100) });
        var strikeGoblin = strikeCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var strikeAction = new CombatAction(CombatActionKind.Attack, strikeCleric.Id, TargetId: strikeGoblin, OptionDamageType: "radiant");
        var strikeSeed = FindSeed(strikeCombat, strikeAction, r => r.Events!.Any(e => e.Kind == "attack_roll" && e.Message is "hit" or "critical"));
        var strikeHit = CombatRules.Apply(strikeCombat, strikeAction, new CombatContext(content), strikeSeed);
        Assert.True(strikeHit.Success, strikeHit.Error);
        Assert.Contains(strikeHit.Events!, e => e.Kind == "option_damage" && e.Message == "divine-strike:Radiant");
        Assert.Contains("divine-strike", strikeHit.State.Combatants[strikeCleric.Id].UsedTurnOptions);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task WarlockActiveOptions_FamiliarAttackGazeLinkAndProtectorsWardExecute()
    {
        var content = Content;

        // Investment of the Chain Master: familiar attacks with Bonus Action and chosen Necrotic/Radiant damage.
        var chainWarlock = this.characterFixture.CreateCharacter(
            "warlock",
            5,
            new AbilityScores(8, 14, 14, 10, 10, 18));
        chainWarlock = SpellRules.InitializeSpellcasting(chainWarlock, content, "warlock", new[] { "eldritch-blast" }, Array.Empty<string>());
        chainWarlock = Configure(chainWarlock, invocations: new[] { "pact-of-the-chain", "investment-of-the-chain-master", "gaze-of-two-minds" });
        chainWarlock = chainWarlock with
        {
            OptionState = new CharacterOptionState { FamiliarFormId = "imp" },
        };
        var ally = this.characterFixture.CreateLevelOne("fighter", name: "Ally");
        var chainState = CreateGameState(chainWarlock, ally);
        var chainCombat = CreateCombat(
            chainState,
            new[] { chainWarlock, ally },
            new[] { ("goblin-warrior", new GridPosition(2, 0), 100) },
            new[] { new GridPosition(0, 0), new GridPosition(1, 0) });
        var chainGoblin = chainCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var familiarAction = new CombatAction(
            CombatActionKind.UseOption,
            chainWarlock.Id,
            TargetId: chainGoblin,
            OptionId: "familiar-attack",
            OptionDamageType: "radiant");
        var familiarSeed = FindSeed(chainCombat, familiarAction, r => r.Events!.Any(e => e.Kind == "familiar_attack" && e.Message is "hit" or "critical"));
        var familiarAttack = CombatRules.Apply(chainCombat, familiarAction, new CombatContext(content), familiarSeed);
        Assert.True(familiarAttack.Success, familiarAttack.Error);
        Assert.Contains(familiarAttack.Events!, e => e.Kind == "familiar_attack");
        Assert.Contains(familiarAttack.Events!, e => e.Kind == "damage" && e.Message == "Radiant");
        Assert.Equal(0, familiarAttack.State.Allowances[chainWarlock.Id].BonusActions);
        Assert.True(familiarAttack.State.Combatants[chainGoblin].Hp < 100);

        // Gaze of Two Minds links a willing adjacent ally as a Bonus Action.
        var gazeCombat = CreateCombat(
            chainState,
            new[] { chainWarlock, ally },
            new[] { ("goblin-warrior", new GridPosition(2, 0), 100) },
            new[] { new GridPosition(0, 0), new GridPosition(1, 0) });
        var gaze = CombatRules.Apply(
            gazeCombat,
            new CombatAction(CombatActionKind.UseOption, chainWarlock.Id, TargetId: ally.Id, OptionId: "gaze-of-two-minds"),
            new CombatContext(content),
            RngState.Create(2));
        Assert.True(gaze.Success, gaze.Error);
        Assert.Equal(ally.Id, gaze.State.Combatants[chainWarlock.Id].Character!.OptionState.GazeTargetId);
        Assert.Equal(0, gaze.State.Allowances[chainWarlock.Id].BonusActions);

        // Gift of the Protectors prevents a named ally from dropping to 0 HP once per Long Rest.
        var warden = this.characterFixture.CreateCharacter(
            "warlock",
            9,
            new AbilityScores(8, 14, 14, 10, 10, 18));
        warden = SpellRules.InitializeSpellcasting(warden, content, "warlock", new[] { "eldritch-blast" }, Array.Empty<string>());
        warden = Configure(warden, invocations: new[] { "pact-of-the-tome", "gift-of-the-protectors" });
        Assert.True(OptionMechanicsRules.TryNameProtectorWards(warden, content, new[] { ally.Id }, out warden, out var wardError), wardError);
        var wardState = CreateGameState(warden, ally);
        var wardCombat = CreateCombat(
            wardState,
            new[] { warden, ally },
            new[] { ("goblin-warrior", new GridPosition(0, 1), 100) },
            new[] { new GridPosition(0, 0), new GridPosition(1, 0) });
        var monsterId = wardCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var monsterAction = content.Monsters["goblin-warrior"].Actions.First(a => a.Mechanics?.AttackBonus is not null);
        var weakenedAlly = wardCombat.Combatants[ally.Id] with { Hp = 1 };
        wardCombat = wardCombat.WithCombatant(weakenedAlly) with
        {
            InitiativeOrder = new[] { monsterId, warden.Id, ally.Id },
            CurrentTurnIndex = 0,
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [monsterId] = CombatantAllowances.ForTurn(30),
                [warden.Id] = CombatantAllowances.None with { Reactions = 1 },
                [ally.Id] = CombatantAllowances.None with { Reactions = 1 },
            },
        };
        var monsterAttack = new CombatAction(CombatActionKind.Attack, monsterId, TargetId: ally.Id, ActionName: monsterAction.Id);
        var wardSeed = FindSeed(wardCombat, monsterAttack, r => r.Events!.Any(e => e.Kind == "attack_roll" && e.Message is "hit" or "critical"));
        var warded = CombatRules.Apply(wardCombat, monsterAttack, new CombatContext(content), wardSeed);
        Assert.True(warded.Success, warded.Error);
        Assert.Contains(warded.Events!, e => e.Kind == "ward_triggered" && e.ActorId == warden.Id && e.TargetId == ally.Id);
        Assert.Equal(1, warded.State.Combatants[ally.Id].Hp);
        Assert.False(warded.State.Combatants[ally.Id].IsDead);
        var wardResourceKey = OptionMechanicsRules.GetOptionResourceKey("gift-of-the-protectors");
        Assert.Equal(1, warded.State.Combatants[warden.Id].Character!.Progression.FeatureResourceUses[wardResourceKey]);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task RestSwapFeatures_UpdateResistancesCircleSpellsAndElementalAffinity()
    {
        var content = Content;

        // Fiendish Resilience swaps damage type on a Short or Long Rest.
        var warlock = this.characterFixture.CreateCharacter("warlock", 10);
        warlock = Configure(
            warlock,
            subclassId: "fiend-patron",
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:warlock:fiendish-resilience"] = new[] { "fire" },
            });
        Assert.Contains("fire", CharacterEffectRules.Derive(warlock, content).Resistances);
        Assert.Contains(OptionMechanicsRules.GetRestSwapGroups(warlock, content, ProgressionRestKind.ShortRest), g => g.Key == "class:warlock:fiendish-resilience");
        Assert.True(
            OptionMechanicsRules.ValidateAndApplyRestSwaps(
                warlock,
                content,
                ProgressionRestKind.ShortRest,
                new Dictionary<string, IReadOnlyList<string>> { ["class:warlock:fiendish-resilience"] = new[] { "cold" } },
                out var swappedWarlock,
                out var errors,
                out _),
            string.Join(" ", errors));
        var swappedEffects = CharacterEffectRules.Derive(swappedWarlock, content);
        Assert.Contains("cold", swappedEffects.Resistances);
        Assert.DoesNotContain("fire", swappedEffects.Resistances);

        // Circle of the Land swaps land type on a Long Rest and grants level-appropriate circle spells.
        var druid = this.characterFixture.CreateCharacter("druid", 5);
        druid = druid with { Inventory = InventoryRules.AddItem(druid.Inventory, content.Items, "component-pouch").Inventory };
        druid = SpellRules.InitializeSpellcasting(
            druid,
            content,
            "druid",
            new[] { "druidcraft" },
            Array.Empty<string>());
        druid = Configure(
            druid,
            subclassId: "circle-of-the-land",
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:druid:circle-of-the-land-spells"] = new[] { "arid" },
            });
        var aridEffects = CharacterEffectRules.Derive(druid, content);
        Assert.Contains("blur", aridEffects.AlwaysPreparedSpells);
        Assert.Contains("burning-hands", aridEffects.AlwaysPreparedSpells);
        Assert.Contains("fire-bolt", aridEffects.AlwaysPreparedSpells);
        Assert.Contains("fireball", aridEffects.AlwaysPreparedSpells);
        Assert.DoesNotContain("blight", aridEffects.AlwaysPreparedSpells);
        Assert.DoesNotContain("wall-of-stone", aridEffects.AlwaysPreparedSpells);
        Assert.Contains(SpellRules.GetCastOptions(druid, content, "fireball").Options, o => o.Source.Kind == SpellCastSourceKind.SpellSlot);
        var longGroups = OptionMechanicsRules.GetRestSwapGroups(druid, content, ProgressionRestKind.LongRest);
        var landGroup = Assert.Single(longGroups, g => g.Key == "class:druid:circle-of-the-land-spells");
        Assert.Contains(landGroup.Options, o => o.Id == "arid");
        Assert.Contains(landGroup.Options, o => o.Id == "polar");
        Assert.DoesNotContain(OptionMechanicsRules.GetRestSwapGroups(druid, content, ProgressionRestKind.ShortRest), g => g.Key == "class:druid:circle-of-the-land-spells");
        Assert.True(
            OptionMechanicsRules.ValidateAndApplyRestSwaps(
                druid,
                content,
                ProgressionRestKind.LongRest,
                new Dictionary<string, IReadOnlyList<string>> { ["class:druid:circle-of-the-land-spells"] = new[] { "polar" } },
                out var polarDruid,
                out var circleErrors,
                out _),
            string.Join(" ", circleErrors));
        var polarEffects = CharacterEffectRules.Derive(polarDruid, content);
        Assert.Contains("fog-cloud", polarEffects.AlwaysPreparedSpells);
        Assert.Contains("ray-of-frost", polarEffects.AlwaysPreparedSpells);
        Assert.Contains("sleet-storm", polarEffects.AlwaysPreparedSpells);
        Assert.DoesNotContain("fireball", polarEffects.AlwaysPreparedSpells);

        // Draconic Elemental Affinity grants resistance and adds Charisma modifier to matching spell damage rolls.
        var sorcerer = this.characterFixture.CreateCharacter(
            "sorcerer",
            6,
            new AbilityScores(8, 14, 14, 10, 10, 18));
        sorcerer = Configure(
            sorcerer,
            subclassId: "draconic-sorcery",
            featureChoices: new Dictionary<string, string[]>
            {
                ["class:sorcerer:elemental-affinity"] = new[] { "fire" },
            });
        var affinityEffects = CharacterEffectRules.Derive(sorcerer, content);
        Assert.Contains("fire", affinityEffects.Resistances);
        Assert.Equal(4, OptionMechanicsRules.GetSpellDamageBonus(sorcerer, affinityEffects, content.Spells["fireball"], DamageType.Fire, content));
        Assert.Equal(0, OptionMechanicsRules.GetSpellDamageBonus(sorcerer, affinityEffects, content.Spells["magic-missile"], DamageType.Force, content));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task EvocationSavant_NewSpellSlotLevelGrantsFreeEvocationSpellbookChoice()
    {
        var content = Content;
        var wizard = this.characterFixture.CreateCharacter("wizard", 4);
        wizard = SpellRules.InitializeSpellcasting(
            wizard,
            content,
            "wizard",
            new[] { "acid-splash", "chill-touch", "dancing-lights" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" });
        wizard = wizard with
        {
            Progression = wizard.Progression with
            {
                ExperiencePoints = 6500,
                SubclassByClass = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["wizard"] = "evoker" },
            },
        };
        var options = ProgressionRules.GetLevelUpOptions(wizard, content);
        var freeGroup = Assert.Single(options.PendingGroups, group => group.Key == "class:wizard:evocation-savant:slot-level-3");
        Assert.Contains(freeGroup.Options, option => option.Id == "fireball");
        Assert.All(freeGroup.Options, option => Assert.Equal("Evocation", option.Metadata!["school"]));
        Assert.DoesNotContain(freeGroup.Options, option => option.Id == "alarm");

        var cantripGroup = Assert.Single(options.PendingGroups, group => group.Key == "cantrips");
        var cantripPick = cantripGroup.Options.First(option => option.Id != "fire-bolt").Id;
        var bookGroup = Assert.Single(options.PendingGroups, group => group.Key == "spellbook");
        var existingBook = wizard.Spellcasting.Spellbook.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bookPicks = bookGroup.Options.Where(option => !existingBook.Contains(option.Id)).Take(2).Select(option => option.Id).ToArray();
        var afterBook = ProgressionRules.EvaluateLevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                CantripChoices: new[] { cantripPick },
                SpellbookChoices: bookPicks,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [freeGroup.Key] = new[] { "fireball" } }));
        Assert.Empty(afterBook.Errors);
        Assert.DoesNotContain(afterBook.PendingGroups, group => group.Key == freeGroup.Key);
        var preparedGroup = Assert.Single(afterBook.PendingGroups, group => group.Key == "prepared-spells");
        var preparedPicks = preparedGroup.Options.Take(preparedGroup.MinPicks).Select(option => option.Id).ToArray();
        var result = ProgressionRules.LevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                CantripChoices: new[] { cantripPick },
                SpellbookChoices: bookPicks,
                PreparedSpellChoices: preparedPicks,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [freeGroup.Key] = new[] { "fireball" } }),
            RngState.Create(1));
        Assert.Equal(5, result.Character.Level);
        Assert.Contains("fireball", result.Character.Spellcasting.Spellbook);
        await Task.CompletedTask;
    }

    [Fact]
    public void SaveCodecV9_RoundTripsStructuredOptionStateAndCombatTurnTracking()
    {
        var content = Content;
        var warlock = this.characterFixture.CreateCharacter("warlock", 5);
        warlock = warlock with
        {
            OptionState = new CharacterOptionState
            {
                PactWeaponItemId = "mace",
                PactWeaponDamageType = "radiant",
                FamiliarFormId = "imp",
                GazeTargetId = Guid.NewGuid(),
                ProtectorWardIds = new[] { Guid.NewGuid() },
                FamiliarResistanceDamageType = "fire",
                FamiliarResistanceRound = 2,
            },
            Spellcasting = SpellcastingState.Empty with
            {
                ActiveConcentrationSpellId = "hex",
                ActiveConcentrationAdvantage = true,
            },
        };
        var state = CreateGameState(warlock);
        var combat = CreateCombat(state, new[] { warlock }, new[] { ("goblin-warrior", new GridPosition(1, 0), 100) });
        combat = combat.WithCombatant(combat.Combatants[warlock.Id] with
        {
            UsedTurnOptions = new[] { "eldritch-smite" },
            ExtraAttacksRemaining = 1,
            AttackedThisTurn = new[] { combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id },
            MultiattackDefenseSourceId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id,
        });
        var saved = state with { ActiveCombat = combat };
        var bytes = SaveCodec.Serialize(saved);
        var decoded = SaveCodec.Decode(bytes);
        Assert.Equal(SaveCodec.CurrentSchemaVersion, decoded.Envelope.SchemaVersion);
        var restoredCharacter = decoded.State.Characters[warlock.Id];
        Assert.Equal("mace", restoredCharacter.OptionState.PactWeaponItemId);
        Assert.Equal("radiant", restoredCharacter.OptionState.PactWeaponDamageType);
        Assert.Equal("imp", restoredCharacter.OptionState.FamiliarFormId);
        Assert.Equal(warlock.OptionState.GazeTargetId, restoredCharacter.OptionState.GazeTargetId);
        Assert.Equal(warlock.OptionState.ProtectorWardIds, restoredCharacter.OptionState.ProtectorWardIds);
        Assert.Equal("fire", restoredCharacter.OptionState.FamiliarResistanceDamageType);
        Assert.True(restoredCharacter.Spellcasting.ActiveConcentrationAdvantage);
        var restoredCombatant = decoded.State.ActiveCombat!.Combatants[warlock.Id];
        Assert.Equal(new[] { "eldritch-smite" }, restoredCombatant.UsedTurnOptions);
        Assert.Equal(1, restoredCombatant.ExtraAttacksRemaining);
        Assert.Equal(saved.ActiveCombat!.Combatants[warlock.Id].AttackedThisTurn, restoredCombatant.AttackedThisTurn);
        Assert.Equal(saved.ActiveCombat.Combatants[warlock.Id].MultiattackDefenseSourceId, restoredCombatant.MultiattackDefenseSourceId);
        _ = content;
    }
}

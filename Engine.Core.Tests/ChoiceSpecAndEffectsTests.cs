namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class ChoiceSpecAndEffectsTests
{
    private readonly TestContentFixture contentFixture = new();
    private readonly TestCharacterFixture characterFixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.contentFixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task Content_AllClassesSubclassesAndSpeciesChoices_UseUnifiedChoiceSpecMetadata()
    {
        var content = await this.LoadContentAsync();

        Assert.Equal(12, content.Classes.Count);
        Assert.Equal(28, content.Classes["warlock"].ChoiceOptionSets!["eldritch-invocations"].Count);
        Assert.Equal(10, content.Classes["sorcerer"].ChoiceOptionSets!["metamagic"].Count);

        var expectedClassSpecs = new Dictionary<string, (string Kind, int Count)[]>
        {
            ["barbarian"] = new[] { ("weaponMastery", 2), ("skill", 1), ("feat", 1) },
            ["bard"] = new[] { ("skill", 2), ("feat", 1) },
            ["cleric"] = new[] { ("fixedOptions", 1), ("fixedOptions", 1), ("feat", 1) },
            ["druid"] = new[] { ("fixedOptions", 1), ("fixedOptions", 1), ("feat", 1) },
            ["fighter"] = new[] { ("feat", 1), ("weaponMastery", 3), ("feat", 1) },
            ["monk"] = new[] { ("feat", 1) },
            ["paladin"] = new[] { ("weaponMastery", 2), ("feat", 1), ("feat", 1) },
            ["ranger"] = new[] { ("weaponMastery", 2), ("skill", 1), ("language", 2), ("feat", 1), ("skill", 2), ("feat", 1) },
            ["rogue"] = new[] { ("skill", 2), ("language", 1), ("weaponMastery", 2), ("feat", 1) },
            ["sorcerer"] = new[] { ("optionSet", 2), ("optionSet", 2), ("optionSet", 2), ("feat", 1) },
            ["warlock"] = new[] { ("invocations", 1), ("spell", 1), ("spell", 1), ("spell", 1), ("spell", 1), ("feat", 1) },
            ["wizard"] = new[] { ("skill", 1), ("spell", 1), ("spell", 1), ("feat", 1), ("spell", 2) },
        };

        foreach (var classDefinition in content.Classes.Values)
        {
            var actual = classDefinition.LevelFeatures.Values
                .SelectMany(lf => lf.Features)
                .SelectMany(f => ChoiceRules.GetSpecs(f.Mechanics).Select(s => (f.Id, s.Kind, s.Count)))
                .ToArray();
            foreach (var feature in AllFeatures(classDefinition))
            {
                var mechanics = feature.Mechanics;
                if (mechanics is null)
                {
                    continue;
                }

                Assert.False(mechanics.RequiresChoice, $"{classDefinition.Id}/{feature.Id} still has legacy requiresChoice");
                Assert.True(string.IsNullOrEmpty(mechanics.ChoiceKind));
                Assert.Null(mechanics.ChoiceOptions);
                Assert.Null(mechanics.ChoiceCount);
                Assert.Null(mechanics.SkillReferences);
                Assert.False(mechanics.SkillReferencesRestricted);
            }

            Assert.Equal(expectedClassSpecs[classDefinition.Id], actual.Select(x => (x.Kind, x.Count)).ToArray());
        }

        var expectedSubclassSpecs = new Dictionary<(string ClassId, string SubclassId), (string Kind, int Count)[]>
        {
            [("bard", "college-of-lore")] = new[] { ("skill", 3), ("spell", 2) },
            [("druid", "circle-of-the-land")] = new[] { ("fixedOptions", 1) },
            [("fighter", "champion")] = new[] { ("feat", 1) },
            [("ranger", "hunter")] = new[] { ("fixedOptions", 1), ("fixedOptions", 1) },
            [("sorcerer", "draconic-sorcery")] = new[] { ("damageType", 1) },
            [("warlock", "fiend-patron")] = new[] { ("damageType", 1) },
            [("wizard", "evoker")] = new[] { ("spell", 2) },
        };

        foreach (var classDefinition in content.Classes.Values)
        {
            foreach (var subclass in classDefinition.Subclasses ?? Array.Empty<SubclassDefinition>())
            {
                var actual = subclass.LevelFeatures.Values
                    .SelectMany(lf => lf.Features)
                    .SelectMany(f => ChoiceRules.GetSpecs(f.Mechanics).Select(s => (s.Kind, s.Count)))
                    .ToArray();
                var expected = expectedSubclassSpecs.TryGetValue((classDefinition.Id, subclass.Id), out var expectedValue)
                    ? expectedValue
                    : Array.Empty<(string, int)>();
                Assert.Equal(expected, actual);
            }
        }

        // Species traits with choices.
        Assert.Equal("skill", content.Species["elf"].Traits.Single(t => t.Id == "keen-senses").Mechanics!.ChoiceSpec!.Kind);
        Assert.Equal("skill", content.Species["human"].Traits.Single(t => t.Id == "skillful").Mechanics!.ChoiceSpec!.Kind);
        Assert.Equal("feat", content.Species["human"].Traits.Single(t => t.Id == "versatile").Mechanics!.ChoiceSpec!.Kind);

        // Every option set definition is complete and has unique ids.
        foreach (var classDefinition in content.Classes.Values)
        {
            foreach (var set in classDefinition.ChoiceOptionSets ?? new Dictionary<string, IReadOnlyList<ChoiceOptionDefinition>>())
            {
                Assert.NotEmpty(set.Value);
                Assert.Equal(set.Value.Count, set.Value.Select(o => o.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
                Assert.All(set.Value, option =>
                {
                    Assert.False(string.IsNullOrWhiteSpace(option.Name));
                    Assert.False(string.IsNullOrWhiteSpace(option.Description));
                });
            }
        }

        // SRD-specific choice features are present at the right levels.
        var sorcerer = content.Classes["sorcerer"];
        Assert.Equal(2, ChoiceRules.GetSpecs(sorcerer.LevelFeatures[10].Features.Single(f => f.Id == "metamagic-10").Mechanics).Single().Count);
        Assert.Equal(2, ChoiceRules.GetSpecs(sorcerer.LevelFeatures[17].Features.Single(f => f.Id == "metamagic-17").Mechanics).Single().Count);
        var warlock = content.Classes["warlock"];
        foreach (var level in new[] { 11, 13, 15, 17 })
        {
            Assert.Contains(warlock.LevelFeatures[level].Features, f => f.Id.StartsWith("mystic-arcanum", StringComparison.Ordinal));
        }

        var magicalDiscoveries = content.Classes["bard"].Subclasses!.Single(s => s.Id == "college-of-lore")
            .LevelFeatures[6].Features.Single(f => f.Id == "magical-discoveries").Mechanics!.ChoiceSpec!;
        Assert.Equal("spell", magicalDiscoveries.Kind);
        Assert.Equal(2, magicalDiscoveries.Count);
        Assert.Equal(new[] { "cleric", "druid", "wizard" }, magicalDiscoveries.SpellLists!);
        Assert.True(magicalDiscoveries.AllowCantrips);
        Assert.True(magicalDiscoveries.CastableOnly);
    }

    [Fact]
    public async Task CharacterEffects_DeriveDefenseArcheryAndInvocationEffectsIntoSheetAndCombat()
    {
        var content = await this.LoadContentAsync();

        var fighter = this.characterFixture.CreateLevelOne("fighter");
        fighter = fighter with
        {
            Progression = fighter.Progression with { FeatIds = new[] { "defense" } },
            Inventory = InventoryRules.AddItem(fighter.Inventory, content.Items, "chain-mail", 1).Inventory,
        };
        var baseAc = InventoryRules.GetArmorClass(fighter.Inventory, content.Items, fighter.AbilityScores);
        var fighterSheet = CharacterSheet.FromCharacter(fighter, content);
        Assert.Equal(baseAc + 1, fighterSheet.ArmorClass);
        Assert.Equal(1, fighterSheet.Effects!.ArmorClassBonus);

        var archer = this.characterFixture.CreateLevelOne("fighter");
        archer = archer with
        {
            Progression = archer.Progression with { FeatIds = new[] { "archery" } },
            Inventory = InventoryRules.AddItem(archer.Inventory, content.Items, "shortbow", 1).Inventory,
        };
        var archerSheet = CharacterSheet.FromCharacter(archer, content);
        Assert.Equal(2, archerSheet.Effects!.AttackBonuses["ranged"]);
        var bow = Assert.Single(archerSheet.WeaponAttacks, a => a.ItemId == "shortbow");
        var noArcherySheet = CharacterSheet.FromCharacter(archer with { Progression = archer.Progression with { FeatIds = Array.Empty<string>() } }, content);
        var noArcheryBow = Assert.Single(noArcherySheet.WeaponAttacks, a => a.ItemId == "shortbow");
        Assert.Equal(noArcheryBow.AttackBonus + 2, bow.AttackBonus);

        var warlock = this.characterFixture.CreateCharacter("warlock", 5);
        warlock = warlock with
        {
            Spellcasting = SpellcastingState.Empty with
            {
                KnownInvocations = new[]
                {
                    "armor-of-shadows",
                    "devils-sight",
                    "eldritch-mind",
                    "gift-of-the-depths",
                    "witch-sight",
                },
            },
        };
        var effects = CharacterEffectRules.Derive(warlock, content);
        Assert.Contains("mage-armor", effects.InnateSpells);
        Assert.True(effects.HasAdvantage("concentration-save"));
        Assert.Equal(120, effects.SeeInDarknessFeet);
        Assert.True(effects.SwimSpeedEqualsBaseSpeed);
        Assert.True(effects.WaterBreathing);
        Assert.Equal(30, effects.TruesightFeet);

        var sheet = CharacterSheet.FromCharacter(warlock, content);
        Assert.Equal(effects.SeeInDarknessFeet, sheet.Effects!.SeeInDarknessFeet);
        Assert.Equal(SpellRules.GetSpellAttackBonus(warlock, content), sheet.SpellAttackBonus);

        // Alert implements Initiative Proficiency now; its Initiative Swap remains explicitly deferred (ADR 0041).
        var alertCharacter = this.characterFixture.CreateLevelOne("fighter") with
        {
            Progression = this.characterFixture.CreateLevelOne("fighter").Progression with { FeatIds = new[] { "alert" } },
        };
        var alertEffects = CharacterEffectRules.Derive(alertCharacter, content);
        Assert.True(alertEffects.InitiativeProficiency);
        Assert.Contains("initiative-swap", alertEffects.DeferredEffects);
        Assert.Empty(alertEffects.UnrecognizedEffects);
        var pactWeaponEffects = CharacterEffectRules.Derive(
            warlock with { Spellcasting = SpellcastingState.Empty with { KnownInvocations = new[] { "pact-of-the-blade" } } },
            content);
        Assert.Contains("necrotic", pactWeaponEffects.PactWeaponDamageTypes);
        Assert.Contains("psychic", pactWeaponEffects.PactWeaponDamageTypes);
        Assert.Contains("radiant", pactWeaponEffects.PactWeaponDamageTypes);
        Assert.True(pactWeaponEffects.PactWeaponCharismaSubstitution);
        Assert.True(pactWeaponEffects.PactWeaponSpellcastingFocus);
        Assert.Empty(pactWeaponEffects.DeferredEffects);
    }

    [Fact]
    public async Task RepeatableInvocationOptions_AllowDuplicatesWithDistinctSubChoices()
    {
        var content = await this.LoadContentAsync();
        var warlock = this.characterFixture.CreateCharacter("warlock", 2);
        var spec = content.Classes["warlock"].LevelFeatures[1].Features
            .Single(f => f.Id == "eldritch-invocations-1").Mechanics!.ChoiceSpec! with { Count = 2 };
        var ctx = new ChoiceRuleContext
        {
            Character = warlock,
            Content = content,
            ClassId = "warlock",
            ClassLevel = 2,
        };

        var duplicateNonRepeatable = ChoiceRules.ValidateSelection(
            "class:warlock:invocations",
            spec,
            new[] { "armor-of-shadows", "armor-of-shadows" },
            ctx);
        Assert.NotEmpty(duplicateNonRepeatable.Errors);

        var repeatable = ChoiceRules.ValidateSelection(
            "class:warlock:invocations",
            spec,
            new[] { "lessons-of-the-first-ones", "lessons-of-the-first-ones" },
            ctx);
        Assert.Empty(repeatable.Errors);
        Assert.Equal(2, repeatable.CanonicalSelection.Count);

        var subGroups = ChoiceRules.BuildSubChoiceGroups("class:warlock:invocations", spec, repeatable.CanonicalSelection, ctx);
        Assert.Equal(2, subGroups.Count);
        Assert.Equal("class:warlock:invocations:lessons-of-the-first-ones:0:feat", subGroups[0].Key);
        Assert.Equal("class:warlock:invocations:lessons-of-the-first-ones:1:feat", subGroups[1].Key);
        var feasible = subGroups[0].Options.Take(2).Select(o => o.Id).ToArray();

        var same = ChoiceRules.ValidateSubChoices(
            subGroups,
            new Dictionary<string, IReadOnlyList<string>>
            {
                [subGroups[0].Key] = new[] { feasible[0] },
                [subGroups[1].Key] = new[] { feasible[0] },
            },
            ctx,
            out _);
        Assert.Contains(same.Errors, e => e.Code == "invalid_choice_duplicate");

        var distinct = ChoiceRules.ValidateSubChoices(
            subGroups,
            new Dictionary<string, IReadOnlyList<string>>
            {
                [subGroups[0].Key] = new[] { feasible[0] },
                [subGroups[1].Key] = new[] { feasible[1] },
            },
            ctx,
            out var missing);
        Assert.Empty(distinct.Errors);
        Assert.Empty(missing);
        Assert.Equal(2, distinct.Canonical.Count);
    }

    [Fact]
    public async Task WarlockCreation_ResolvesInvocationPickerAndSubChoices()
    {
        var content = await this.LoadContentAsync();
        var state = CharacterCreationRules.CreateDraft(Guid.NewGuid());
        state = Apply(state, new CreationChoice(CreationChoiceKind.SelectClass, Id: "warlock"), content);
        var warlockClass = content.Classes["warlock"];
        state = Apply(
            state,
            new CreationChoice(CreationChoiceKind.SelectSkills, Ids: warlockClass.SkillOptions.Take(2).ToArray()),
            content);
        state = Apply(state, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "acolyte"), content);
        state = Apply(state, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"), content);
        state = Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: new Dictionary<Ability, int>
                {
                    [Ability.Strength] = 15,
                    [Ability.Dexterity] = 14,
                    [Ability.Constitution] = 13,
                    [Ability.Intelligence] = 12,
                    [Ability.Wisdom] = 10,
                    [Ability.Charisma] = 8,
                },
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Intelligence] = 2, [Ability.Wisdom] = 1 }),
            content);
        state = Apply(
            state,
            new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"),
            content);
        Assert.Equal(CreationStep.FeaturesAndLanguages, state.CurrentStep);

        var sawInvocationPicker = false;
        var seenKeys = new List<string>();
        while (state.CurrentStep == CreationStep.FeaturesAndLanguages)
        {
            var step = CharacterCreationRules.GetStepOptions(state, content);
            var key = step.Metadata!["choiceKey"];
            seenKeys.Add(key);
            string[] picks;
            if (key == "class:warlock:invocations")
            {
                sawInvocationPicker = true;
                Assert.Contains(step.Options, o => o.Id == "pact-of-the-tome");
                picks = new[] { "pact-of-the-tome" };
            }
            else if (key == "species:human:versatile")
            {
                picks = new[] { "alert" };
            }
            else
            {
                picks = step.Options.Take(step.MinSelections).Select(o => o.Id).ToArray();
            }

            Assert.NotEmpty(picks);
            state = Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: key, Ids: picks), content);
        }

        Assert.True(sawInvocationPicker);
        Assert.Contains("class:warlock:invocations", seenKeys);
        Assert.True(seenKeys.Contains("class:warlock:invocations:pact-of-the-tome:0:cantrips"), string.Join("\n", seenKeys));
        Assert.True(seenKeys.Contains("class:warlock:invocations:pact-of-the-tome:0:rituals"), string.Join("\n", seenKeys));
        Assert.Equal(CreationStep.Spells, state.CurrentStep);

        var warlockSpells = SpellRules.GetSpellList(this.characterFixture.CreateLevelOne("warlock"), content, "warlock");
        var cantrips = new[] { "eldritch-blast", warlockSpells.First(s => s.Level == 0 && s.Id != "eldritch-blast").Id };
        var prepared = warlockSpells.Where(s => s.Level == 1).OrderBy(s => s.Id, StringComparer.Ordinal).Take(2).Select(s => s.Id).ToArray();
        state = Apply(
            state,
            new CreationChoice(CreationChoiceKind.SetSpells, Cantrips: cantrips, PreparedSpells: prepared),
            content);
        Assert.Equal(CreationStep.Details, state.CurrentStep);

        state = Apply(state, new CreationChoice(CreationChoiceKind.SetName, Id: "Zed", SecondaryId: "Neutral"), content);
        var completed = CharacterCreationRules.Complete(state, content, characterId: Guid.NewGuid());
        Assert.True(completed.Success, completed.Error?.Message);
        var character = completed.Character!;
        Assert.Contains("pact-of-the-tome", character.Spellcasting.Invocations);
        Assert.Equal(3, character.Progression.ChoiceSubSelections["class:warlock:invocations:pact-of-the-tome:0:cantrips"].Count);
        Assert.Equal(2, character.Progression.ChoiceSubSelections["class:warlock:invocations:pact-of-the-tome:0:rituals"].Count);
        Assert.False(character.Progression.FeatureChoices.ContainsKey("class:warlock:invocations"));
    }

    [Fact]
    public async Task WarlockLevelUp_OffersInvocationQuotaOptionsAndValidatesSubChoicesAtomic()
    {
        var content = await this.LoadContentAsync();
        var warlock = this.characterFixture.CreateCharacter("warlock", 1);
        var warlockSpells = SpellRules.GetSpellList(warlock, content, "warlock");
        var cantrips = new[] { "eldritch-blast", "prestidigitation" };
        var prepared = warlockSpells.Where(s => s.Level == 1).OrderBy(s => s.Id, StringComparer.Ordinal).Take(2).Select(s => s.Id).ToArray();
        warlock = SpellRules.InitializeSpellcasting(warlock, content, "warlock", cantrips, prepared, invocations: new[] { "armor-of-shadows" });
        warlock = warlock with { Progression = warlock.Progression with { ExperiencePoints = 300 } };

        var options = ProgressionRules.GetLevelUpOptions(warlock, content);
        Assert.Empty(options.SkippedChoiceNotes);
        var invocationGroup = Assert.Single(options.PendingGroups, g => g.Key == "class:warlock:invocations");
        Assert.Equal(2, invocationGroup.MinPicks);
        Assert.Contains(invocationGroup.Options, o => o.Id == "agonizing-blast");
        Assert.DoesNotContain(invocationGroup.Options, o => o.Id == "armor-of-shadows");
        var preparedGroup = Assert.Single(options.PendingGroups, g => g.Key == "prepared-spells");
        var preparedPicks = preparedGroup.Options.Take(preparedGroup.MinPicks).Select(o => o.Id).ToArray();

        var invitePicks = new[] { "agonizing-blast", "eldritch-mind" };
        var withoutSub = ProgressionRules.EvaluateLevelUp(
            warlock,
            content,
            new LevelUpChoices(
                "warlock",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [invocationGroup.Key] = invitePicks },
                PreparedSpellChoices: preparedPicks));
        Assert.False(withoutSub.CanCommit);
        Assert.Empty(withoutSub.Errors);
        var subGroup = Assert.Single(withoutSub.PendingGroups, g => g.Key == "class:warlock:invocations:agonizing-blast:0:cantrip");
        Assert.Equal(LevelUpChoiceKind.OptionSubChoice, subGroup.Kind);
        Assert.Contains("eldritch-blast", subGroup.Options.Select(o => o.Id));
        Assert.DoesNotContain("prestidigitation", subGroup.Options.Select(o => o.Id));

        var invalidSub = ProgressionRules.EvaluateLevelUp(
            warlock,
            content,
            new LevelUpChoices(
                "warlock",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [invocationGroup.Key] = invitePicks },
                SubChoices: new Dictionary<string, IReadOnlyList<string>> { [subGroup.Key] = new[] { "prestidigitation" } },
                PreparedSpellChoices: preparedPicks));
        Assert.False(invalidSub.CanCommit);
        Assert.Contains(invalidSub.Errors, e => e.GroupKey == subGroup.Key);

        var preview = ProgressionRules.EvaluateLevelUp(
            warlock,
            content,
            new LevelUpChoices(
                "warlock",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [invocationGroup.Key] = invitePicks },
                SubChoices: new Dictionary<string, IReadOnlyList<string>> { [subGroup.Key] = new[] { "eldritch-blast" } },
                PreparedSpellChoices: preparedPicks));
        Assert.True(preview.CanCommit, string.Join("; ", preview.Errors.Select(e => e.Message)));
        Assert.Contains(preview.Preview!.ChosenFeatureChoices, c => c.OptionId == "agonizing-blast");
        Assert.Contains(preview.Preview.ChosenFeatureChoices, c => c.GroupKey == subGroup.Key && c.OptionId == "eldritch-blast");

        var result = ProgressionRules.LevelUp(
            warlock,
            content,
            new LevelUpChoices(
                "warlock",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [invocationGroup.Key] = invitePicks },
                SubChoices: new Dictionary<string, IReadOnlyList<string>> { [subGroup.Key] = new[] { "eldritch-blast" } },
                PreparedSpellChoices: preparedPicks),
            RngState.Create(1));
        Assert.Equal(2, result.Character.Level);
        Assert.Contains("armor-of-shadows", result.Character.Spellcasting.Invocations);
        Assert.Contains("agonizing-blast", result.Character.Spellcasting.Invocations);
        Assert.Contains("eldritch-mind", result.Character.Spellcasting.Invocations);
        Assert.Equal(new[] { "eldritch-blast" }, result.Character.Progression.ChoiceSubSelections[subGroup.Key]);
        Assert.False(result.Character.Progression.FeatureChoices.ContainsKey("class:warlock:invocations"));
    }

    private static IEnumerable<FeatureDefinition> AllFeatures(ClassDefinition classDefinition)
        => classDefinition.LevelFeatures.Values.SelectMany(lf => lf.Features)
            .Concat((classDefinition.Subclasses ?? Array.Empty<SubclassDefinition>()).SelectMany(sc => sc.LevelFeatures.Values.SelectMany(lf => lf.Features)));

    private static CreationState Apply(CreationState state, CreationChoice choice, GameContent content)
    {
        var result = CharacterCreationRules.ApplyChoice(state, choice, content);
        Assert.True(result.Success, result.Error?.Message);
        return result.State;
    }
}

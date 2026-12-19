namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class SpellRulesTests
{
    private static readonly Lazy<GameContent> LazyContent = new(() =>
    {
        var fixture = new TestContentFixture();
        return new JsonContentLoader(fixture.ContentRoot).LoadAsync().GetAwaiter().GetResult();
    });

    private readonly TestCharacterFixture characterFixture = new();

    private static GameContent Content => LazyContent.Value;

    private Character CreateWizard(int level = 1, IReadOnlyList<string>? preparedOverride = null)
    {
        var wizard = this.characterFixture.CreateCharacter("wizard", level);
        var cantrips = new[] { "fire-bolt", "light", "prestidigitation" };
        var spellbook = new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands", "chromatic-orb" };
        var prepared = preparedOverride ?? new[] { "magic-missile", "shield", "detect-magic", "charm-person" };
        var book = spellbook.Concat(prepared).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return SpellRules.InitializeSpellcasting(wizard, Content, "wizard", cantrips, prepared, book);
    }

    [Fact]
    public void InitializeSpellcasting_SetsSlotsCantripsPreparedSpellbookAndMath()
    {
        var wizard = this.CreateWizard();

        Assert.Equal(3, SpellRules.GetMaxCantrips(wizard, Content, "wizard"));
        Assert.Equal(4, SpellRules.GetMaxPreparedSpells(wizard, Content, "wizard"));
        Assert.Equal(1, SpellRules.GetMaxCastableSpellLevel(wizard, Content, "wizard"));
        Assert.Equal(2, wizard.Spellcasting.SlotsRemaining[1]);
        Assert.Equal(6, wizard.Spellcasting.Spellbook.Count);
        Assert.Equal(3, wizard.Spellcasting.Cantrips.Count);
        Assert.Equal(4, wizard.Spellcasting.PreparedSpells.Count);
        Assert.Equal(Ability.Intelligence, SpellRules.GetSpellcastingAbility(wizard, Content, "wizard"));
        Assert.Equal(8 + 2 + wizard.AbilityScores.Modifier(Ability.Intelligence), SpellRules.GetSpellSaveDC(wizard, Content, "wizard"));
        Assert.Equal(2 + wizard.AbilityScores.Modifier(Ability.Intelligence), SpellRules.GetSpellAttackBonus(wizard, Content, "wizard"));
        Assert.Contains(SpellRules.GetSpellList(wizard, Content, "wizard"), s => s.Id == "fireball");
        Assert.True(SpellRules.UsesSpellbook(Content.Classes["wizard"]));
        Assert.True(SpellRules.IsPactMagicClass(Content.Classes["warlock"]));
        Assert.False(SpellRules.IsPactMagicClass(Content.Classes["wizard"]));
        Assert.Throws<InvalidOperationException>(() => SpellRules.GetSpellSaveDC(this.characterFixture.CreateLevelOne("fighter"), Content));

        Assert.Throws<InvalidOperationException>(() => SpellRules.InitializeSpellcasting(
            this.characterFixture.CreateLevelOne("wizard"),
            Content,
            "wizard",
            new[] { "fire-bolt", "light", "prestidigitation", "ray-of-frost" },
            new[] { "magic-missile" },
            new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands", "chromatic-orb" }));
        Assert.Throws<InvalidOperationException>(() => SpellRules.InitializeSpellcasting(
            this.characterFixture.CreateLevelOne("wizard"),
            Content,
            "wizard",
            new[] { "fire-bolt" },
            new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands" },
            new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands", "chromatic-orb" }));
        Assert.Throws<InvalidOperationException>(() => SpellRules.InitializeSpellcasting(
            this.characterFixture.CreateLevelOne("wizard"),
            Content,
            "wizard",
            new[] { "fire-bolt" },
            new[] { "cure-wounds" },
            new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands", "chromatic-orb" }));
    }

    [Fact]
    public void CastOptionsAndCastSpell_ConsumeSlotsRitualAndCantripRules()
    {
        var wizard = this.CreateWizard();

        var cantripOptions = SpellRules.GetCastOptions(wizard, Content, "fire-bolt");
        Assert.True(cantripOptions.CanCast);
        var cantripCast = SpellRules.CastSpell(wizard, Content, "fire-bolt", cantripOptions.Options[0].Source);
        Assert.Equal(0, cantripCast.EffectiveSlotLevel);
        Assert.Equal(2, cantripCast.Character.Spellcasting.SlotsRemaining[1]);
        Assert.Equal(new DiceExpression(1, 10, 0), Assert.Single(cantripCast.Effects).Dice);

        var missileOptions = SpellRules.GetCastOptions(wizard, Content, "magic-missile");
        Assert.True(missileOptions.CanCast);
        var slotOption = Assert.Single(missileOptions.Options);
        Assert.Equal(SpellCastSourceKind.SpellSlot, slotOption.Source.Kind);
        Assert.Equal(1, slotOption.Source.SlotLevel);
        var cast = SpellRules.CastSpell(wizard, Content, "magic-missile", slotOption.Source);
        Assert.Equal(1, cast.Character.Spellcasting.SlotsRemaining[1]);
        Assert.Equal(new DiceExpression(1, 4, 1), Assert.Single(cast.Effects).Dice);
        Assert.True(SpellRules.GetCastOptions(cast.Character, Content, "magic-missile").CanCast);
        var castSecond = SpellRules.CastSpell(cast.Character, Content, "magic-missile", slotOption.Source);
        Assert.False(castSecond.Character.Spellcasting.SlotsRemaining.ContainsKey(1));
        Assert.False(SpellRules.GetCastOptions(castSecond.Character, Content, "magic-missile").CanCast);

        var detectOptions = SpellRules.GetCastOptions(wizard, Content, "detect-magic");
        Assert.Equal(2, detectOptions.Options.Count);
        var ritualOption = detectOptions.Options.Single(o => o.Source.Kind == SpellCastSourceKind.Ritual);
        var ritualCast = SpellRules.CastSpell(wizard, Content, "detect-magic", ritualOption.Source);
        Assert.Equal(2, ritualCast.Character.Spellcasting.SlotsRemaining[1]);
        Assert.True(ritualCast.StartedConcentration);
        Assert.Equal("detect-magic", ritualCast.Character.Spellcasting.ActiveConcentrationSpellId);
        Assert.Equal(Engine.Core.Domain.DurationType.Minutes, ritualCast.Character.Spellcasting.ActiveConcentrationDuration!.Type);
        Assert.Equal(10, ritualCast.Character.Spellcasting.ActiveConcentrationDuration!.Value);
        Assert.True(ritualCast.Character.Spellcasting.ActiveConcentrationDuration!.RequiresConcentration);

        var unprepared = wizard with
        {
            Spellcasting = wizard.Spellcasting with { PreparedSpells = new[] { "magic-missile", "shield", "charm-person", "burning-hands" } },
        };
        var bookRitual = SpellRules.GetCastOptions(unprepared, Content, "detect-magic");
        Assert.True(bookRitual.CanCast);
        Assert.Contains(bookRitual.Options, o => o.Source.Kind == SpellCastSourceKind.Ritual);
        Assert.DoesNotContain(bookRitual.Options, o => o.Source.Kind == SpellCastSourceKind.SpellSlot);

        var unsupported = SpellRules.GetCastOptions(wizard, Content, "wish");
        Assert.False(unsupported.CanCast);
        Assert.Contains(unsupported.Errors, e => e.Contains("UnsupportedSpell", StringComparison.Ordinal));
        Assert.Throws<InvalidOperationException>(() => SpellRules.CastSpell(wizard, Content, "wish", new SpellCastSource(SpellCastSourceKind.Innate)));

        var silenced = SpellRules.GetCastOptions(wizard, Content, "magic-missile", new SpellCastEnvironment(CanSpeak: false));
        Assert.False(silenced.CanCast);
        Assert.Contains(silenced.Errors, e => e.Contains("Verbal", StringComparison.Ordinal));
        var bound = SpellRules.GetCastOptions(wizard, Content, "magic-missile", new SpellCastEnvironment(FreeHands: 0));
        Assert.False(bound.CanCast);
        Assert.Contains(bound.Errors, e => e.Contains("free hand", StringComparison.OrdinalIgnoreCase));
        var bonusTurn = SpellRules.GetCastOptions(wizard, Content, "magic-missile", new SpellCastEnvironment(BonusActionSpellCastThisTurn: true));
        Assert.False(bonusTurn.CanCast);
    }

    [Fact]
    public void SpellScaling_HandlesCantripsUpcastingAndDeterministicRolls()
    {
        var fireBolt = Content.Spells["fire-bolt"];
        Assert.Equal(new DiceExpression(1, 10, 0), Assert.Single(SpellRules.GetScaledEffects(fireBolt, 0, 1)).Dice);
        Assert.Equal(new DiceExpression(2, 10, 0), Assert.Single(SpellRules.GetScaledEffects(fireBolt, 0, 5)).Dice);
        Assert.Equal(new DiceExpression(3, 10, 0), Assert.Single(SpellRules.GetScaledEffects(fireBolt, 0, 11)).Dice);
        Assert.Equal(new DiceExpression(4, 10, 0), Assert.Single(SpellRules.GetScaledEffects(fireBolt, 0, 17)).Dice);

        var fireball = Content.Spells["fireball"];
        Assert.Equal(new DiceExpression(8, 6, 0), Assert.Single(SpellRules.GetScaledEffects(fireball, 3, 5)).Dice);
        Assert.Equal(new DiceExpression(10, 6, 0), Assert.Single(SpellRules.GetScaledEffects(fireball, 5, 9)).Dice);
        var cureWounds = Content.Spells["cure-wounds"];
        Assert.Equal(new DiceExpression(6, 8, 0), Assert.Single(SpellRules.GetScaledEffects(cureWounds, 3, 5)).Dice);

        var first = SpellRules.RollSpellEffects(fireball, 3, 5, RngState.Create(123));
        var second = SpellRules.RollSpellEffects(fireball, 3, 5, RngState.Create(123));
        Assert.Equal(first.Rng, second.Rng);
        Assert.Equal(8UL, first.Rng.Counter);
        Assert.Equal(first.Effects.Single().Roll!.Value.Total, second.Effects.Single().Roll!.Value.Total);
        Assert.InRange(first.Effects.Single().Roll!.Value.Total, 8, 48);
    }

    [Fact]
    public void CastingLeveledSpell_WithMaterialComponentChecksFocus()
    {
        var wizard = CreateWizard(5, new[] { "fireball", "magic-missile" });
        Assert.Equal(2, wizard.Spellcasting.SlotsRemaining[3]);
        var noFocus = SpellRules.GetCastOptions(wizard, Content, "fireball", new SpellCastEnvironment(HasSpellFocus: false));
        Assert.False(noFocus.CanCast);
        Assert.Contains(noFocus.Errors, e => e.Contains("material", StringComparison.OrdinalIgnoreCase));

        var options = SpellRules.GetCastOptions(wizard, Content, "fireball");
        Assert.True(options.CanCast);
        var cast = SpellRules.CastSpell(wizard, Content, "fireball", new SpellCastSource(SpellCastSourceKind.SpellSlot, 3));
        Assert.Equal(1, cast.Character.Spellcasting.SlotsRemaining[3]);
        Assert.Equal(new DiceExpression(8, 6, 0), Assert.Single(cast.Effects).Dice);
    }

    [Fact]
    public void Concentration_ReplacesChecksAndAutoBreaksOnIncapacitation()
    {
        var wizard = CreateWizard(3, new[] { "magic-missile", "shield", "detect-magic", "hold-person" });
        var detect = SpellRules.CastSpell(wizard, Content, "detect-magic", new SpellCastSource(SpellCastSourceKind.SpellSlot, 1));
        Assert.Equal("detect-magic", detect.Character.Spellcasting.ActiveConcentrationSpellId);

        var hold = SpellRules.CastSpell(detect.Character, Content, "hold-person", new SpellCastSource(SpellCastSourceKind.SpellSlot, 2));
        Assert.Equal("detect-magic", hold.EndedConcentrationSpellId);
        Assert.Equal("hold-person", hold.Character.Spellcasting.ActiveConcentrationSpellId);
        Assert.Equal(Engine.Core.Domain.DurationType.Minutes, hold.Character.Spellcasting.ActiveConcentrationDuration!.Type);
        Assert.Equal(1, hold.Character.Spellcasting.ActiveConcentrationDuration!.Value);

        var autoBreak = hold.Character with
        {
            ActiveEffects = new[]
            {
                new ActiveEffect { Id = "incap", SourceId = "test", ConditionId = "incapacitated" },
            },
        };
        var autoFailed = SpellRules.CheckConcentration(autoBreak, Content, 10, RngState.Create(7));
        Assert.False(autoFailed.Maintained);
        Assert.Equal("hold-person", autoFailed.EndedSpellId);
        Assert.Null(autoFailed.Character.Spellcasting.ActiveConcentrationSpellId);

        ConcentrationCheckResult? succeeded = null;
        ConcentrationCheckResult? failed = null;
        for (ulong seed = 1; seed <= 50 && (succeeded is null || failed is null); seed++)
        {
            var result = SpellRules.CheckConcentration(hold.Character, Content, 10, RngState.Create(seed));
            if (result.Maintained)
            {
                succeeded = result;
                Assert.Equal(10, result.Dc);
                Assert.NotNull(result.Character.Spellcasting.ActiveConcentrationSpellId);
            }
            else
            {
                failed = result;
                Assert.Null(result.Character.Spellcasting.ActiveConcentrationSpellId);
                Assert.Equal("hold-person", result.EndedSpellId);
            }
        }

        Assert.NotNull(succeeded);
        Assert.NotNull(failed);

        var ended = SpellRules.EndConcentration(hold.Character);
        Assert.Equal("hold-person", ended.EndedSpellId);
        Assert.Null(ended.Character.Spellcasting.ActiveConcentrationSpellId);
        Assert.Null(SpellRules.EndConcentration(ended.Character).EndedSpellId);
    }

    [Fact]
    public void PrepareSpells_ValidatesRestCombatSpellbookLimitsAndAlwaysPrepared()
    {
        var wizard = this.CreateWizard();
        var prepared = SpellRules.PrepareSpells(wizard, Content, "wizard", new[] { "magic-missile", "shield", "charm-person", "burning-hands" });
        Assert.Equal(4, prepared.Spellcasting.PreparedSpells.Count);
        Assert.Throws<InvalidOperationException>(() => SpellRules.PrepareSpells(wizard, Content, "wizard", new[] { "magic-missile" }, inCombat: true));
        Assert.Throws<InvalidOperationException>(() => SpellRules.PrepareSpells(wizard, Content, "wizard", new[] { "magic-missile" }, completedLongRest: false));
        Assert.Throws<InvalidOperationException>(() => SpellRules.PrepareSpells(wizard, Content, "wizard", new[] { "jump" }));
        Assert.Throws<InvalidOperationException>(() => SpellRules.PrepareSpells(wizard, Content, "wizard", new[] { "fire-bolt" }));
        Assert.Throws<InvalidOperationException>(() => SpellRules.PrepareSpells(wizard, Content, "wizard", new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands" }));

        var always = wizard with
        {
            Spellcasting = wizard.Spellcasting with { AlwaysPreparedSpells = new[] { "detect-magic" } },
        };
        Assert.Throws<InvalidOperationException>(() => SpellRules.PrepareSpells(always, Content, "wizard", new[] { "detect-magic" }));
        var preparedAlways = SpellRules.PrepareSpells(always, Content, "wizard", new[] { "magic-missile", "shield", "charm-person" });
        Assert.Contains("detect-magic", preparedAlways.Spellcasting.AlwaysPrepared);

        var cleric = this.characterFixture.CreateLevelOne("cleric");
        var clericList = SpellRules.GetSpellList(cleric, Content, "cleric");
        var clericCantrips = clericList.Where(s => s.Level == 0).Take(2).Select(s => s.Id).ToArray();
        var clericPrepared = clericList.Where(s => s.Level == 1).Take(2).Select(s => s.Id).ToArray();
        var initializedCleric = SpellRules.InitializeSpellcasting(cleric, Content, "cleric", clericCantrips, clericPrepared);
        Assert.Equal(2, initializedCleric.Spellcasting.SlotsRemaining[1]);
        var newPrepared = clericList.Where(s => s.Level == 1).Skip(2).Take(2).Select(s => s.Id).ToArray();
        var reprepared = SpellRules.PrepareSpells(initializedCleric, Content, "cleric", newPrepared);
        Assert.Equal(newPrepared, reprepared.Spellcasting.PreparedSpells);
        Assert.Throws<InvalidOperationException>(() => SpellRules.InitializeSpellcasting(cleric, Content, "cleric", clericCantrips, clericPrepared, spellbook: new[] { "magic-missile" }));
    }

    [Fact]
    public void Spellbook_AddRemoveCostsAndLevelUpAdditions()
    {
        var wizard = this.CreateWizard();
        var wizardList = SpellRules.GetSpellList(wizard, Content, "wizard");
        var addable = wizardList.First(s => s.Level == 1 && !wizard.Spellcasting.Spellbook.Contains(s.Id, StringComparer.OrdinalIgnoreCase));
        var withAdded = SpellRules.AddSpellToSpellbook(wizard, Content, "wizard", addable.Id);
        Assert.Contains(addable.Id, withAdded.Spellcasting.Spellbook);
        Assert.Throws<InvalidOperationException>(() => SpellRules.AddSpellToSpellbook(withAdded, Content, "wizard", addable.Id));
        Assert.Throws<InvalidOperationException>(() => SpellRules.AddSpellToSpellbook(wizard, Content, "wizard", "cure-wounds"));
        Assert.Throws<InvalidOperationException>(() => SpellRules.AddSpellToSpellbook(wizard, Content, "wizard", "fire-bolt"));
        var withRemoved = SpellRules.RemoveSpellFromSpellbook(withAdded, Content, "wizard", addable.Id);
        Assert.DoesNotContain(addable.Id, withRemoved.Spellcasting.Spellbook);
        Assert.Throws<InvalidOperationException>(() => SpellRules.RemoveSpellFromSpellbook(wizard, Content, "wizard", addable.Id));

        Assert.Equal(new SpellbookCost(2, 50), SpellRules.GetSpellbookCopyCost(1));
        Assert.Equal(new SpellbookCost(6, 150), SpellRules.GetSpellbookCopyCost(3));
        Assert.Equal(new SpellbookCost(1, 10), SpellRules.GetSpellbookRemovalCost(1));
        Assert.Equal(new SpellbookCost(3, 30), SpellRules.GetSpellbookRemovalCost(3));
        Assert.Equal(6, SpellRules.GetSpellbookLevelUpAdditions(1));
        Assert.Equal(2, SpellRules.GetSpellbookLevelUpAdditions(5));
    }

    [Fact]
    public void RecoverSlots_RestoresOnLongRestAndPactMagicOnShortRest()
    {
        var wizard = this.CreateWizard();
        var cast = SpellRules.CastSpell(wizard, Content, "magic-missile", new SpellCastSource(SpellCastSourceKind.SpellSlot, 1));
        var depleted = SpellRules.CastSpell(cast.Character, Content, "magic-missile", new SpellCastSource(SpellCastSourceKind.SpellSlot, 1));
        Assert.Empty(depleted.Character.Spellcasting.SlotsRemaining);
        var shortRest = SpellRules.RecoverSlots(depleted.Character, Content, ProgressionRestKind.ShortRest);
        Assert.Empty(shortRest.Spellcasting.SlotsRemaining);
        var longRest = SpellRules.RecoverSlots(depleted.Character, Content, ProgressionRestKind.LongRest);
        Assert.Equal(2, longRest.Spellcasting.SlotsRemaining[1]);

        var warlock = this.characterFixture.CreateLevelOne("warlock");
        var warlockList = SpellRules.GetSpellList(warlock, Content, "warlock");
        var cantrips = warlockList.Where(s => s.Level == 0).Take(2).Select(s => s.Id).ToArray();
        var prepared = warlockList.Where(s => s.Level == 1).Take(2).Select(s => s.Id).ToArray();
        var initialized = SpellRules.InitializeSpellcasting(
            warlock,
            Content,
            "warlock",
            cantrips,
            prepared,
            invocations: new[] { "invocation-test" });
        Assert.Equal(1, SpellRules.GetMaxInvocations(initialized, Content, "warlock"));
        Assert.Equal(1, initialized.Spellcasting.SlotsRemaining[1]);
        Assert.Single(initialized.Spellcasting.Invocations);
        var bolt = SpellRules.CastSpell(initialized, Content, prepared[0], new SpellCastSource(SpellCastSourceKind.SpellSlot, 1));
        Assert.Empty(bolt.Character.Spellcasting.SlotsRemaining);
        var warlockShortRest = SpellRules.RecoverSlots(bolt.Character, Content, ProgressionRestKind.ShortRest);
        Assert.Equal(1, warlockShortRest.Spellcasting.SlotsRemaining[1]);
        Assert.Throws<InvalidOperationException>(() => SpellRules.InitializeSpellcasting(
            warlock,
            Content,
            "warlock",
            cantrips,
            prepared,
            invocations: new[] { "invocation-1", "invocation-2" }));
    }

    [Fact]
    public void FreeCastAndInnateSources_ConsumeUsesWithoutSlots()
    {
        var wizard = this.CreateWizard() with
        {
            Spellcasting = this.CreateWizard().Spellcasting with
            {
                FreeCastUses = new Dictionary<string, int> { ["spell:magic-missile"] = 1 },
                InnateSpells = new[] { "fire-bolt" },
            },
        };
        var options = SpellRules.GetCastOptions(wizard, Content, "magic-missile");
        Assert.Contains(options.Options, o => o.Source.Kind == SpellCastSourceKind.FreeCast && o.Source.SourceId == "spell:magic-missile");
        var freeCast = SpellRules.CastSpell(wizard, Content, "magic-missile", new SpellCastSource(SpellCastSourceKind.FreeCast, SourceId: "spell:magic-missile"));
        Assert.Equal(2, freeCast.Character.Spellcasting.SlotsRemaining[1]);
        Assert.Equal(0, freeCast.Character.Spellcasting.FreeCastUses!["spell:magic-missile"]);
        Assert.DoesNotContain(SpellRules.GetCastOptions(freeCast.Character, Content, "magic-missile").Options, o => o.Source.Kind == SpellCastSourceKind.FreeCast);
        var innate = SpellRules.GetCastOptions(wizard, Content, "fire-bolt");
        Assert.Contains(innate.Options, o => o.Source.Kind == SpellCastSourceKind.Innate);
        var innateCast = SpellRules.CastSpell(wizard, Content, "fire-bolt", new SpellCastSource(SpellCastSourceKind.Innate));
        Assert.Equal(0, innateCast.EffectiveSlotLevel);
        Assert.Equal(2, innateCast.Character.Spellcasting.SlotsRemaining[1]);
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool SpellbookCosts_ScaleWithSpellLevel(int rawLevel)
    {
        var level = (int)(Math.Abs((long)rawLevel) % 9) + 1;
        return SpellRules.GetSpellbookCopyCost(level) == new SpellbookCost(2 * level, 50 * level)
            && SpellRules.GetSpellbookRemovalCost(level) == new SpellbookCost(level, 10 * level);
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool CantripMultiplier_IsMonotonicAndBounded(int rawLevel)
    {
        var level = (int)(Math.Abs((long)rawLevel) % 20) + 1;
        var multiplier = SpellRules.GetCantripDiceMultiplier(level);
        var next = SpellRules.GetCantripDiceMultiplier(Math.Min(20, level + 1));
        return multiplier is >= 1 and <= 4 && next >= multiplier;
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool RollingSpellEffects_AdvancesRngByTotalDiceCount(int rawSeed)
    {
        var seed = RngState.Create((ulong)(Math.Abs((long)rawSeed) + 1));
        var fireball = Content.Spells["fireball"];
        var result = SpellRules.RollSpellEffects(fireball, 5, 9, seed);
        var diceCount = result.Effects.Sum(e => e.Dice?.Count ?? 0);
        return result.Rng.Counter == seed.Counter + (ulong)diceCount
            && result.Rng.Seed == seed.Seed;
    }
}

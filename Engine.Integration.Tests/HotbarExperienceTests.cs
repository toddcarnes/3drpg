namespace Engine.Integration.Tests;

using Engine.Protocol;
using UI.TUI;
using Xunit;

public sealed class HotbarExperienceTests
{
    private static readonly Guid CharacterId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void DigitKeyDetection_AcceptsUnmodifiedDigitsOnly()
    {
        for (var digit = 0; digit <= 9; digit++)
        {
            var key = DigitKey((char)('0' + digit));
            Assert.True(HotbarRules.TryGetDigitSlot(key, out var slotIndex));
            Assert.Equal(digit, slotIndex);
        }

        Assert.False(HotbarRules.TryGetDigitSlot(new ConsoleKeyInfo('\u0001', ConsoleKey.D1, shift: false, alt: false, control: true), out _));
        Assert.False(HotbarRules.TryGetDigitSlot(new ConsoleKeyInfo('1', ConsoleKey.D1, shift: false, alt: true, control: false), out _));
        Assert.False(HotbarRules.TryGetDigitSlot(new ConsoleKeyInfo('q', ConsoleKey.Q, shift: false, alt: false, control: false), out _));
    }

    [Fact]
    public void Assign_MovesExistingActionAndDeduplicatesSlots()
    {
        var item = new HotbarSlotAssignment
        {
            Kind = HotbarActionKind.Item,
            ContentId = "Potion-Of-Healing",
            DisplayName = "Potion of Healing",
        };
        var spell = new HotbarSlotAssignment
        {
            Kind = HotbarActionKind.Spell,
            ContentId = "fireball",
            DisplayName = "Fireball",
        };

        var slots = HotbarRules.Assign(null, 2, item);
        slots = HotbarRules.Assign(slots, 7, item);
        slots = HotbarRules.Assign(slots, 4, spell);

        Assert.Null(slots[2]);
        Assert.Equal("Potion-Of-Healing", slots[7]!.ContentId);
        Assert.Equal("fireball", slots[4]!.ContentId);
        Assert.Equal(7, HotbarRules.FindExistingSlot(slots, item));
        Assert.Equal(2, slots.Count(slot => slot is not null));

        var normalized = HotbarRules.NormalizeSlots(new HotbarSlotAssignment?[]
        {
            null,
            item,
            new HotbarSlotAssignment
            {
                Kind = HotbarActionKind.Item,
                ContentId = "potion-of-healing",
                DisplayName = "Duplicate",
            },
            new HotbarSlotAssignment
            {
                Kind = HotbarActionKind.Item,
                ContentId = "   ",
                DisplayName = "Invalid",
            },
            new HotbarSlotAssignment
            {
                Kind = HotbarActionKind.Item,
                ContentId = "rope",
                DisplayName = "Rope",
            },
        });
        Assert.Equal(HotbarRules.SlotCount, normalized.Length);
        Assert.Equal("Potion-Of-Healing", normalized[1]!.ContentId);
        Assert.Null(normalized[2]);
        Assert.Null(normalized[3]);
        Assert.Equal("rope", normalized[4]!.ContentId);

        var cleared = HotbarRules.Clear(slots, 7);
        Assert.Null(cleared[7]);
        Assert.DoesNotContain(HotbarRules.ClearAll(), slot => slot is not null);
    }

    [Fact]
    public void Settings_NormalizesHotbarsAndRoundTripsPerCharacter()
    {
        var settings = new ClientSettings
        {
            Hotbars = new Dictionary<string, HotbarSlotAssignment?[]>
            {
                [CharacterId.ToString("N")] = new HotbarSlotAssignment?[]
                {
                    new HotbarSlotAssignment
                    {
                        Kind = HotbarActionKind.Spell,
                        ContentId = "magic-missile",
                        DisplayName = "Magic Missile",
                    },
                    new HotbarSlotAssignment { Kind = HotbarActionKind.Item, ContentId = "", DisplayName = "Bad" },
                },
                ["not-a-guid"] = new HotbarSlotAssignment?[]
                {
                    new HotbarSlotAssignment { Kind = HotbarActionKind.Item, ContentId = "rope", DisplayName = "Rope" },
                },
            },
        };

        var normalized = settings.Normalized();
        var slots = HotbarRules.GetSlots(normalized, CharacterId);
        Assert.Equal("magic-missile", slots[0]!.ContentId);
        Assert.Null(slots[1]);
        Assert.Single(normalized.Hotbars);
        Assert.True(HotbarRules.HasAnyAssignments(normalized));

        var updated = HotbarRules.Assign(slots, 9, new HotbarSlotAssignment
        {
            Kind = HotbarActionKind.Item,
            ContentId = "rope",
            DisplayName = "Rope",
        });
        HotbarRules.SetSlots(normalized, CharacterId, updated);
        var stored = HotbarRules.GetSlots(normalized, CharacterId);
        Assert.Equal("magic-missile", stored[0]!.ContentId);
        Assert.Equal("rope", stored[9]!.ContentId);

        HotbarRules.SetSlots(normalized, CharacterId, HotbarRules.ClearAll());
        Assert.Empty(normalized.Hotbars);
        Assert.False(HotbarRules.HasAnyAssignments(normalized));
    }

    [Fact]
    public void EvaluateSlots_ReportsEmptyUnavailableAndAvailableStates()
    {
        var slots = HotbarRules.NormalizeSlots(new HotbarSlotAssignment?[]
        {
            Item("potion-of-healing", "Potion of Healing"),
            Item("rope", "Rope"),
            Item("alchemists-fire", "Alchemist's Fire"),
            Spell("fireball", "Fireball"),
            Spell("cure-wounds", "Cure Wounds"),
            Spell("unsupported-spell", "Unsupported Spell"),
            Spell("missing-spell", "Missing Spell"),
            Spell("prepared-but-missing", "Prepared But Missing"),
        });
        var detail = BuildDetail(inCombat: false);

        var empty = HotbarRules.EvaluateSlot(slots, 9, detail, inCombat: false);
        Assert.Equal(HotbarSlotState.Empty, empty.State);
        Assert.Equal("Hotbar slot 9 is unassigned.", empty.StatusMessage);

        var potion = HotbarRules.EvaluateSlot(slots, 0, detail, inCombat: false);
        Assert.Equal(HotbarSlotState.Available, potion.State);
        Assert.Equal("x2", potion.Summary);
        Assert.Equal("Potion of Healing", potion.DisplayName);
        Assert.Null(potion.StatusMessage);

        var rope = HotbarRules.EvaluateSlot(slots, 1, detail, inCombat: false);
        Assert.Equal(HotbarSlotState.Unavailable, rope.State);
        Assert.Equal("Hotbar 1 (Rope): not usable.", rope.StatusMessage);

        var alchemistsFire = HotbarRules.EvaluateSlot(slots, 2, detail, inCombat: false);
        Assert.Equal(HotbarSlotState.Unavailable, alchemistsFire.State);
        Assert.Equal("Hotbar 2 (Alchemist's Fire): offensive items can only be used in combat.", alchemistsFire.StatusMessage);
        Assert.Equal(HotbarSlotState.Available, HotbarRules.EvaluateSlot(slots, 2, detail, inCombat: true).State);

        var fireball = HotbarRules.EvaluateSlot(slots, 3, detail, inCombat: false);
        Assert.Equal(HotbarSlotState.Unavailable, fireball.State);
        Assert.Equal("Hotbar 3 (Fireball): not usable outside combat.", fireball.StatusMessage);
        var fireballCombat = HotbarRules.EvaluateSlot(slots, 3, detail, inCombat: true);
        Assert.Equal(HotbarSlotState.Available, fireballCombat.State);
        Assert.Equal("L3", fireballCombat.Summary);

        var cureWounds = HotbarRules.EvaluateSlot(slots, 4, detail, inCombat: false);
        Assert.Equal(HotbarSlotState.Available, cureWounds.State);
        Assert.Equal("L1", cureWounds.Summary);

        var unsupported = HotbarRules.EvaluateSlot(slots, 5, detail, inCombat: true);
        Assert.Equal(HotbarSlotState.Unavailable, unsupported.State);
        Assert.Contains("unsupported — not implemented in this engine", unsupported.StatusMessage, StringComparison.Ordinal);

        var missing = HotbarRules.EvaluateSlot(slots, 6, detail, inCombat: true);
        Assert.Equal(HotbarSlotState.Unavailable, missing.State);
        Assert.Contains("no longer available", missing.StatusMessage, StringComparison.Ordinal);

        var unprepared = HotbarRules.EvaluateSlot(slots, 7, detail, inCombat: true);
        Assert.Equal(HotbarSlotState.Unavailable, unprepared.State);
        Assert.Contains("not prepared", unprepared.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void EvaluateSlots_UsesInventoryAndCharges()
    {
        var slots = HotbarRules.NormalizeSlots(new HotbarSlotAssignment?[]
        {
            Item("wand-of-magic-missiles", "Wand of Magic Missiles"),
            Item("potion-of-healing", "Potion of Healing"),
        });
        var detail = BuildDetail(inCombat: false);
        detail.Inventory = new[]
        {
            new GameInventoryEntryMessage
            {
                EntryId = "wand#1",
                ItemId = "wand-of-magic-missiles",
                Name = "Wand of Magic Missiles",
                Quantity = 1,
                Charges = 5,
                IsUsable = true,
            },
        };

        var wand = HotbarRules.EvaluateSlot(slots, 0, detail, inCombat: false);
        Assert.Equal(HotbarSlotState.Available, wand.State);
        Assert.Equal("5 chg", wand.Summary);

        var depletedPotion = HotbarRules.EvaluateSlot(slots, 1, detail, inCombat: false);
        Assert.Equal(HotbarSlotState.Unavailable, depletedPotion.State);
        Assert.Equal("Hotbar 1 (Potion of Healing): none in inventory.", depletedPotion.StatusMessage);
    }

    [Fact]
    public void DashboardStripAndFooter_WrapAllSlotsAndMarkUnavailableEntries()
    {
        var slots = HotbarRules.NormalizeSlots(new HotbarSlotAssignment?[]
        {
            Item("potion-of-healing", "Potion of Healing"),
            Spell("fireball", "Fireball"),
        });
        var detail = BuildDetail(inCombat: false);
        var views = HotbarRules.BuildSlotViews(slots, detail, inCombat: false);
        Assert.Equal(10, views.Count);
        Assert.Equal("0:Potion of Healing (x2)", views[0].Label);
        Assert.Equal(HotbarSlotState.Available, views[0].State);
        Assert.Equal("1:Fireball!", views[1].Label);
        Assert.Equal(HotbarSlotState.Unavailable, views[1].State);
        Assert.Equal("2:—", views[2].Label);
        Assert.Equal(HotbarSlotState.Empty, views[2].State);

        var wrapped = HotbarRules.WrapSlotViews(views, 28);
        Assert.True(wrapped.Count > 1);
        Assert.All(wrapped, line => Assert.True(string.Join("  ", line.Select(view => view.Label)).Length <= 28));
        Assert.Equal(views.Count, wrapped.Sum(line => line.Count));

        var withoutDetail = HotbarRules.BuildSlotViews(slots, null, inCombat: false);
        Assert.Equal("0:Potion of Healing", withoutDetail[0].Label);
        Assert.Equal(HotbarSlotState.Available, withoutDetail[0].State);

        var footer = HotbarRules.BuildFooterLine(slots, detail, inCombat: false, maxWidth: 40);
        Assert.StartsWith("Hotbar 0:Potion of Healing", footer, StringComparison.Ordinal);
        Assert.EndsWith("...", footer, StringComparison.Ordinal);
        Assert.Equal(40, footer.Length);
        var shortFooter = HotbarRules.BuildFooterLine(slots, detail, inCombat: false, maxWidth: 200);
        Assert.Contains("1:Fireball!", shortFooter, StringComparison.Ordinal);
    }

    [Fact]
    public void HotbarSettings_PersistLegacyDigitOverridesIgnored()
    {
        var bindings = new KeyBindingSet(new Dictionary<string, string>
        {
            [KeyActions.UseItem] = "1",
        });
        Assert.Equal("U", bindings.FormatKey(KeyActions.UseItem));
    }

    private static HotbarSlotAssignment Item(string contentId, string name)
        => new()
        {
            Kind = HotbarActionKind.Item,
            ContentId = contentId,
            DisplayName = name,
        };

    private static HotbarSlotAssignment Spell(string contentId, string name)
        => new()
        {
            Kind = HotbarActionKind.Spell,
            ContentId = contentId,
            DisplayName = name,
        };

    private static ConsoleKeyInfo DigitKey(char digit)
        => new(digit, (ConsoleKey)((int)ConsoleKey.D0 + digit - '0'), shift: false, alt: false, control: false);

    private static GameCharacterDetailResponse BuildDetail(bool inCombat)
    {
        return new GameCharacterDetailResponse
        {
            CharacterId = CharacterId,
            Name = "Hotbar Tester",
            InCombat = inCombat,
            Inventory = new[]
            {
                new GameInventoryEntryMessage
                {
                    EntryId = "potion#1",
                    ItemId = "potion-of-healing",
                    Name = "Potion of Healing",
                    Quantity = 2,
                    IsUsable = true,
                },
                new GameInventoryEntryMessage
                {
                    EntryId = "rope#1",
                    ItemId = "rope",
                    Name = "Rope",
                    Quantity = 1,
                    IsUsable = false,
                },
                new GameInventoryEntryMessage
                {
                    EntryId = "fire#1",
                    ItemId = "alchemists-fire",
                    Name = "Alchemist's Fire",
                    Quantity = 1,
                    IsUsable = true,
                    TargetsEnemy = true,
                },
            },
            CastableSpells = new[]
            {
                new GameSpellOptionMessage
                {
                    SpellId = "fireball",
                    Name = "Fireball",
                    Level = 3,
                    TargetsSelfOrAlly = false,
                },
                new GameSpellOptionMessage
                {
                    SpellId = "cure-wounds",
                    Name = "Cure Wounds",
                    Level = 1,
                    TargetsSelfOrAlly = true,
                },
                new GameSpellOptionMessage
                {
                    SpellId = "unsupported-spell",
                    Name = "Unsupported Spell",
                    Level = 2,
                    TargetsSelfOrAlly = true,
                    Unsupported = true,
                    UnsupportedReason = "not implemented in this engine",
                },
            },
            KnownSpells = new[]
            {
                new GameSpellOptionMessage
                {
                    SpellId = "fireball",
                    Name = "Fireball",
                    Level = 3,
                    IsPrepared = true,
                },
                new GameSpellOptionMessage
                {
                    SpellId = "cure-wounds",
                    Name = "Cure Wounds",
                    Level = 1,
                    IsPrepared = true,
                },
                new GameSpellOptionMessage
                {
                    SpellId = "prepared-but-missing",
                    Name = "Prepared But Missing",
                    Level = 2,
                    IsPrepared = false,
                },
            },
        };
    }
}

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class CharacterAuditTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task Audit_LegacyFighter_DetectsDeterministicAndInteractiveGapsAndRepairsCleanly()
    {
        var content = await this.LoadContentAsync();
        var legacyFighter = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            Name = "OldAria",
            Alignment = null,
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = new AbilityScores(17, 14, 14, 12, 10, 8),
            Progression = ProgressionInputs.LevelOne("fighter") with
            {
                HitPointGains = new[] { 10 },
                FeatIds = new[] { "savage-attacker" },
            },
            CurrentHp = 12,
            MaxHp = 12,
            ProficiencyGrants = new[]
            {
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Athletics, "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Perception, "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Intimidation, "background:soldier"),
                new ProficiencyGrant(ProficiencyKind.SavingThrow, "Strength", "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.SavingThrow, "Constitution", "class:fighter"),
            },
            Languages = Array.Empty<string>(),
            WeaponMasteries = Array.Empty<string>(),
        };

        var audit = CharacterAuditRules.Audit(legacyFighter, content);
        Assert.False(audit.IsComplete);
        Assert.True(audit.HasDeterministicRepairs);
        Assert.True(audit.NeedsPlayerInput);
        Assert.Contains(audit.DeterministicRepairSummaries, s => s.Contains("Common", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(audit.DeterministicRepairSummaries, s => s.Contains("Martial weapons", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(audit.DeterministicRepairSummaries, s => s.Contains("Heavy", StringComparison.OrdinalIgnoreCase));

        var current = CharacterAuditRules.ApplyDeterministicRepairs(legacyFighter, content);
        Assert.Contains("common", current.Languages);

        // Apply each missing interactive choice in order
        var badResult = CharacterAuditRules.ApplyRepairChoice(current, "alignment", new[] { "NotAnAlignment" }, content);
        Assert.False(badResult.Success);

        var r1 = CharacterAuditRules.ApplyRepairChoice(current, "alignment", new[] { "LawfulGood" }, content);
        Assert.True(r1.Success, r1.ErrorMessage);

        var r2 = CharacterAuditRules.ApplyRepairChoice(r1.Character, "species:human:skillful", new[] { SkillIds.Survival }, content);
        Assert.True(r2.Success, r2.ErrorMessage);

        var r3 = CharacterAuditRules.ApplyRepairChoice(r2.Character, "species:human:versatile", new[] { "skilled" }, content);
        Assert.True(r3.Success, r3.ErrorMessage);

        var r4 = CharacterAuditRules.ApplyRepairChoice(r3.Character, "standard-languages", new[] { "dwarvish", "elvish" }, content);
        Assert.True(r4.Success, r4.ErrorMessage);

        var r5 = CharacterAuditRules.ApplyRepairChoice(r4.Character, "background:soldier:tool:0", new[] { "dragonchess" }, content);
        Assert.True(r5.Success, r5.ErrorMessage);

        var r6 = CharacterAuditRules.ApplyRepairChoice(r5.Character, "class:fighter:fighting-style-1", new[] { "defense" }, content);
        Assert.True(r6.Success, r6.ErrorMessage);

        var r7 = CharacterAuditRules.ApplyRepairChoice(r6.Character, "class:fighter:weapon-mastery-1", new[] { "greatsword", "flail", "javelin" }, content);
        Assert.True(r7.Success, r7.ErrorMessage);
        Assert.True(r7.Audit.IsComplete);

        var finalChar = r7.Character;
        Assert.Equal(CharacterAlignment.LawfulGood, finalChar.Alignment);
        Assert.Equal(new[] { "common", "dwarvish", "elvish" }, finalChar.Languages);
        Assert.Equal(new[] { "flail", "greatsword", "javelin" }, finalChar.WeaponMasteries);
        var derived = SkillRules.DeriveProficiencies(finalChar.ProficiencyGrants);
        Assert.Contains("dragonchess", derived.Tools);
        Assert.Contains("Martial weapons", derived.Weapons);
        Assert.Contains("Heavy", derived.Armor);
    }

    [Fact]
    public async Task Audit_LegacyRogueElf_AutoRestoresThievesCantAndRepairsChoices()
    {
        var content = await this.LoadContentAsync();
        var legacyRogue = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            Name = "OldVex",
            Alignment = null,
            ClassId = "rogue",
            SpeciesId = "elf",
            LineageId = "elf-woodelf",
            BackgroundId = "criminal",
            AbilityScores = new AbilityScores(10, 16, 12, 14, 12, 10),
            Progression = ProgressionInputs.LevelOne("rogue") with
            {
                HitPointGains = new[] { 8 },
            },
            CurrentHp = 9,
            MaxHp = 9,
            ProficiencyGrants = new[]
            {
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Acrobatics, "class:rogue"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Deception, "class:rogue"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Investigation, "class:rogue"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Persuasion, "class:rogue"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.SleightOfHand, "background:criminal"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Stealth, "background:criminal"),
                new ProficiencyGrant(ProficiencyKind.SavingThrow, "Dexterity", "class:rogue"),
                new ProficiencyGrant(ProficiencyKind.SavingThrow, "Intelligence", "class:rogue"),
            },
            Languages = Array.Empty<string>(),
            WeaponMasteries = Array.Empty<string>(),
        };

        var current = CharacterAuditRules.ApplyDeterministicRepairs(legacyRogue, content);
        Assert.Contains("common", current.Languages);
        Assert.Contains("thieves-cant", current.Languages);
        Assert.Contains("alert", current.Progression.FeatIds);

        current = CharacterAuditRules.ApplyRepairChoice(current, "alignment", new[] { "ChaoticNeutral" }, content).Character;
        current = CharacterAuditRules.ApplyRepairChoice(current, "species:elf:keen-senses", new[] { SkillIds.Perception }, content).Character;
        current = CharacterAuditRules.ApplyRepairChoice(current, "standard-languages", new[] { "elvish", "dwarvish" }, content).Character;
        current = CharacterAuditRules.ApplyRepairChoice(current, "class:rogue:expertise-1", new[] { SkillIds.Perception, SkillIds.Stealth }, content).Character;
        current = CharacterAuditRules.ApplyRepairChoice(current, "class:rogue:thieves-cant-1", new[] { "abyssal" }, content).Character;
        var done = CharacterAuditRules.ApplyRepairChoice(current, "class:rogue:weapon-mastery-1", new[] { "dagger", "shortbow" }, content);

        Assert.True(done.Success, done.ErrorMessage);
        Assert.True(done.Audit.IsComplete);
        Assert.Equal(new[] { "abyssal", "common", "dwarvish", "elvish", "thieves-cant" }, done.Character.Languages);
        Assert.Equal(new[] { "dagger", "shortbow" }, done.Character.WeaponMasteries);
    }

    [Fact]
    public void CharacterUpcaster_MigratesOlderSchemaVersionAndPreservesCustomChoices()
    {
        var original = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            Name = "ModHero",
            Alignment = CharacterAlignment.NeutralGood,
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = new AbilityScores(16, 14, 14, 10, 12, 8),
            Progression = ProgressionInputs.LevelOne("fighter"),
            CurrentHp = 12,
            MaxHp = 12,
            CustomChoices = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["patron-boon"] = new[] { "Archfey" },
            },
        };

        var oldSchemaBytes = Engine.Core.Save.SaveCodec.SerializeCharacter(original, schemaVersion: 0);
        Assert.Throws<InvalidDataException>(() => Engine.Core.Save.SaveCodec.DecodeCharacter(oldSchemaBytes));

        var upcaster = new TestCharacterUpcaster();
        var decoded = Engine.Core.Save.SaveCodec.DecodeCharacter(oldSchemaBytes, new Engine.Core.Save.ICharacterUpcaster[] { upcaster, new IdentityCharacterUpcaster() });
        Assert.Equal(2, decoded.Warnings.Count);
        Assert.Contains("0 -> 1", decoded.Warnings[0]);
        Assert.Contains("1 -> 2", decoded.Warnings[1]);
        Assert.Equal("ModHero (Migrated)", decoded.Character.Name);
        Assert.Equal(new[] { "Archfey" }, decoded.Character.CustomChoices["patron-boon"]);

        var sheet = CharacterSheet.FromCharacter(decoded.Character);
        Assert.Equal(new[] { "Archfey" }, sheet.CustomChoices["patron-boon"]);
    }

    private sealed class IdentityCharacterUpcaster : Engine.Core.Save.ICharacterUpcaster
    {
        public int FromSchemaVersion => 1;

        public int ToSchemaVersion => 2;

        public Engine.Core.Save.CharacterDto Upcast(Engine.Core.Save.CharacterDto dto) => dto;
    }

    private sealed class TestCharacterUpcaster : Engine.Core.Save.ICharacterUpcaster
    {
        public int FromSchemaVersion => 0;

        public int ToSchemaVersion => 1;

        public Engine.Core.Save.CharacterDto Upcast(Engine.Core.Save.CharacterDto dto)
        {
            dto.Name += " (Migrated)";
            return dto;
        }
    }
}

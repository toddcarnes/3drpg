namespace Engine.Core.Tests;

using Engine.Core.Domain;

public sealed class PartyPropertyTests
{
    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool PlaceNewCharacter_NeverExceedsMaxActive(int rawCount, bool isSolo)
    {
        var party = Party.Empty;
        var count = Normalize(rawCount, 0, 12);
        for (var i = 0; i < count; i++)
        {
            party = PartyRules.PlaceNewCharacter(party, Guid.NewGuid(), Guid.NewGuid(), isSolo).Party;
        }

        return party.Active.Count <= Party.MaxActive
            && party.Roster.Count == count
            && party.Active.All(active => party.Roster.Contains(active))
            && party.Active.Select(m => m.CharacterId).Distinct().Count() == party.Active.Count;
    }

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool DistributeProficiency_BonusIsMonotonicForLevels(int rawLevel)
    {
        var level = Normalize(rawLevel, 1, 19);
        return Engine.Core.Rules.ProficiencyBonus.ForLevel(level) <= Engine.Core.Rules.ProficiencyBonus.ForLevel(level + 1);
    }

    private static int Normalize(int value, int min, int max)
    {
        var range = max - min + 1;
        return (int)(Math.Abs((long)value) % range) + min;
    }
}

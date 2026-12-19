namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Xunit;

public sealed class PartyRulesTests
{
    [Fact]
    public void PlaceNewCharacter_Solo_AutoActivatesWhenSeatFree()
    {
        var result = PartyRules.PlaceNewCharacter(Party.Empty, Guid.NewGuid(), Guid.NewGuid(), isSolo: true);

        Assert.True(result.AddedToActive);
        Assert.Single(result.Party.Active);
        Assert.Single(result.Party.Roster);
        Assert.Equal(result.Member, result.Party.Active[0]);
    }

    [Fact]
    public void PlaceNewCharacter_Multiplayer_OnlyFirstOwnerCharacterActivates()
    {
        var owner = Guid.NewGuid();
        var first = PartyRules.PlaceNewCharacter(Party.Empty, Guid.NewGuid(), owner, isSolo: false);
        var second = PartyRules.PlaceNewCharacter(first.Party, Guid.NewGuid(), owner, isSolo: false);

        Assert.True(first.AddedToActive);
        Assert.False(second.AddedToActive);
        Assert.Single(second.Party.Active);
        Assert.Equal(2, second.Party.Roster.Count);
    }

    [Fact]
    public void PlaceNewCharacter_FullActiveParty_AddsToRosterOnly()
    {
        var party = Party.Empty;
        for (var i = 0; i < Party.MaxActive; i++)
        {
            party = PartyRules.PlaceNewCharacter(party, Guid.NewGuid(), Guid.NewGuid(), isSolo: true).Party;
        }

        var extra = PartyRules.PlaceNewCharacter(party, Guid.NewGuid(), Guid.NewGuid(), isSolo: true);

        Assert.False(extra.AddedToActive);
        Assert.Equal(Party.MaxActive, extra.Party.Active.Count);
        Assert.Equal(Party.MaxActive + 1, extra.Party.Roster.Count);
    }

    [Fact]
    public void PlaceNewCharacter_DuplicateCharacterId_Throws()
    {
        var id = Guid.NewGuid();
        var first = PartyRules.PlaceNewCharacter(Party.Empty, id, Guid.NewGuid(), true);

        Assert.Throws<InvalidOperationException>(() => PartyRules.PlaceNewCharacter(first.Party, id, Guid.NewGuid(), true));
    }

    [Fact]
    public void AddToActive_AddsBenchCharacterAndRejectsDuplicateOrOwnerConflict()
    {
        var ownerA = Guid.NewGuid();
        var ownerB = Guid.NewGuid();
        var activeA = PartyRules.PlaceNewCharacter(Party.Empty, Guid.NewGuid(), ownerA, isSolo: false);
        var activeB = PartyRules.PlaceNewCharacter(activeA.Party, Guid.NewGuid(), ownerB, isSolo: false);
        var benchedB = PartyRules.RemoveFromActive(activeB.Party, activeB.Member.CharacterId);

        var party = PartyRules.AddToActive(benchedB, activeB.Member.CharacterId, isSolo: false);

        Assert.Equal(2, party.Active.Count);
        Assert.Equal(activeB.Member, party.Active[1]);
        Assert.Throws<InvalidOperationException>(() => PartyRules.AddToActive(party, activeB.Member.CharacterId, true));

        var rosterOnlySameOwner = PartyRules.PlaceNewCharacter(party, Guid.NewGuid(), ownerA, isSolo: false);
        Assert.False(rosterOnlySameOwner.AddedToActive);
        Assert.Throws<InvalidOperationException>(() => PartyRules.AddToActive(rosterOnlySameOwner.Party, rosterOnlySameOwner.Member.CharacterId, isSolo: false));

        for (var i = party.Active.Count; i < Party.MaxActive; i++)
        {
            party = PartyRules.PlaceNewCharacter(party, Guid.NewGuid(), Guid.NewGuid(), isSolo: true).Party;
        }

        Assert.Equal(Party.MaxActive, party.Active.Count);
        Assert.Throws<InvalidOperationException>(() => PartyRules.AddToActive(party, rosterOnlySameOwner.Member.CharacterId, isSolo: true));
    }

    [Fact]
    public void RemoveFromActive_BenchesButKeepsRoster()
    {
        var placed = PartyRules.PlaceNewCharacter(Party.Empty, Guid.NewGuid(), Guid.NewGuid(), true);

        var party = PartyRules.RemoveFromActive(placed.Party, placed.Member.CharacterId);

        Assert.Empty(party.Active);
        Assert.Single(party.Roster);
        Assert.Throws<InvalidOperationException>(() => PartyRules.RemoveFromActive(party, placed.Member.CharacterId));
    }

    [Fact]
    public void SwapActive_ReplacesInPlacePreservingOrder()
    {
        var first = PartyRules.PlaceNewCharacter(Party.Empty, Guid.NewGuid(), Guid.NewGuid(), true);
        var second = PartyRules.PlaceNewCharacter(first.Party, Guid.NewGuid(), Guid.NewGuid(), true);
        var benched = PartyRules.PlaceNewCharacter(second.Party, Guid.NewGuid(), Guid.NewGuid(), true);
        var benchParty = PartyRules.RemoveFromActive(benched.Party, benched.Member.CharacterId);

        var swapped = PartyRules.SwapActive(benchParty, first.Member.CharacterId, benched.Member.CharacterId, true);

        Assert.Equal(2, swapped.Active.Count);
        Assert.Equal(benched.Member, swapped.Active[0]);
        Assert.Equal(second.Member, swapped.Active[1]);
        Assert.Equal(3, swapped.Roster.Count);
    }

    [Fact]
    public void ReorderActive_MovesMemberToNewIndex()
    {
        var party = Party.Empty;
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var id = Guid.NewGuid();
            ids.Add(id);
            party = PartyRules.PlaceNewCharacter(party, id, Guid.NewGuid(), true).Party;
        }

        var reordered = PartyRules.ReorderActive(party, ids[0], 2);

        Assert.Equal(ids[1], reordered.Active[0].CharacterId);
        Assert.Equal(ids[2], reordered.Active[1].CharacterId);
        Assert.Equal(ids[0], reordered.Active[2].CharacterId);
        Assert.Throws<ArgumentOutOfRangeException>(() => PartyRules.ReorderActive(party, ids[0], 3));
    }
}

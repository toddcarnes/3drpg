// <copyright file="CrimeJusticeContentTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Tests for Crime, Justice &amp; Law structured content loading and validation (#39).
/// </summary>
public sealed class CrimeJusticeContentTests
{
    private static readonly GameContent RealContent = new JsonContentLoader(FindContentRoot()).LoadAsync().GetAwaiter().GetResult();

    [Fact]
    public void RealContent_LoadsStarterCrimesAndJurisdictions_AndPassesValidation()
    {
        Assert.Contains("petty-theft", RealContent.Crimes.Keys);
        Assert.Contains("trespassing", RealContent.Crimes.Keys);
        Assert.Contains("assault", RealContent.Crimes.Keys);
        Assert.Contains("murder", RealContent.Crimes.Keys);
        Assert.Contains("contraband-possession", RealContent.Crimes.Keys);
        Assert.Contains("jailbreak", RealContent.Crimes.Keys);
        Assert.Contains("watchtower-frontier", RealContent.Jurisdictions.Keys);

        var errors = CrimeJusticeContentValidator.Validate(RealContent);
        Assert.Empty(errors);
    }

    [Fact]
    public void ResolveMigratedIds_RemapsRenamedCrimesAndJurisdictions()
    {
        var crimeId = CrimeJusticeContentValidator.ResolveMigratedCrimeId("theft-minor", RealContent.Crimes.Values, RealContent.Jurisdictions.Values);
        Assert.Equal("petty-theft", crimeId);

        var unchangedCrimeId = CrimeJusticeContentValidator.ResolveMigratedCrimeId("assault", RealContent.Crimes.Values);
        Assert.Equal("assault", unchangedCrimeId);

        var jurisdictionId = CrimeJusticeContentValidator.ResolveMigratedJurisdictionId("watchtower-district", RealContent.Jurisdictions.Values);
        Assert.Equal("watchtower-frontier", jurisdictionId);
    }

    [Fact]
    public void Validator_RejectsInvalidCrimeReferences_WitnessBounds_AndAggravatorCondition()
    {
        var brokenCrime = RealContent.Crimes["murder"] with
        {
            RequiresWitness = true,
            MinWitnessCount = 0,
            NonlethalAlternativeCrimeId = "murder",
            Aggravators = new[]
            {
                new CrimeAggravatorDefinition(
                    Id: "bad-agg",
                    Name: "Bad Aggravator",
                    Description: "References missing flag.",
                    Condition: new ConditionExpression(ConditionKind.Flag, Key: "watchtower.nonexistent_flag", BoolValue: true),
                    BountyMultiplier: 0.5),
            },
            Hooks = new CrimeStoryHooksDefinition(
                DialogueId: "missing-dialogue",
                QuestId: "missing-quest"),
        };

        var mutated = RealContent with
        {
            Crimes = new Dictionary<string, CrimeDefinition>(RealContent.Crimes)
            {
                ["murder"] = brokenCrime,
            },
        };

        var errors = CrimeJusticeContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("requiresWitness is true so minWitnessCount must be >= 1", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("nonlethalAlternativeCrimeId cannot reference itself", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("bountyMultiplier", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("watchtower.nonexistent_flag", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("missing-dialogue", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("missing-quest", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsOverlappingOrGappedWantedTiers()
    {
        var brokenJurisdiction = RealContent.Jurisdictions["watchtower-frontier"] with
        {
            WantedScale = new WantedScaleDefinition(
                MinHeat: 0,
                MaxHeat: 100,
                Tiers: new[]
                {
                    new WantedTierDefinition("low", "Low", 0, 20, WantedGuardResponse.Ignore),
                    new WantedTierDefinition("overlap", "Overlap", 20, 50, WantedGuardResponse.Question),
                    new WantedTierDefinition("gapped", "Gapped", 60, 100, WantedGuardResponse.AttackOnSight),
                }),
        };

        var mutated = RealContent with
        {
            Jurisdictions = new Dictionary<string, JurisdictionDefinition>(RealContent.Jurisdictions)
            {
                ["watchtower-frontier"] = brokenJurisdiction,
            },
        };

        var errors = CrimeJusticeContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("overlaps tier", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("gap between wanted tier", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsUnknownCrossReferencesInJurisdiction()
    {
        var brokenJurisdiction = RealContent.Jurisdictions["watchtower-frontier"] with
        {
            ControllingFactionId = "missing-faction",
            RegionIds = new[] { "missing-region" },
            SceneIds = new[] { "missing-scene" },
            LegalCode = new[]
            {
                new JurisdictionLawEntryDefinition("missing-crime", LawEnforcementStatus.Illegal),
            },
            ContrabandRules = new[]
            {
                new ContrabandRuleDefinition(
                    Id: "bad-contraband",
                    Name: "Bad Contraband",
                    Legality: ContrabandLegality.Banned,
                    CrimeId: "missing-crime",
                    ItemIds: new[] { "missing-item" }),
            },
            Authorities = new[]
            {
                new AuthorityGuardTemplateDefinition(
                    Id: "bad-guard",
                    Name: "Bad Guard",
                    Role: AuthorityRole.PatrolGuard,
                    NpcIds: new[] { "missing-npc" },
                    BribeSkillId: "missing-skill"),
            },
            Prisons = new[]
            {
                new PrisonFacilityDefinition(
                    Id: "bad-prison",
                    Name: "Bad Prison",
                    SceneId: "missing-scene",
                    Capacity: 2,
                    SecurityLevel: 2,
                    JailbreakCrimeId: "missing-crime"),
            },
            InterJurisdictionAgreements = new[]
            {
                new JurisdictionAgreementDefinition(
                    TargetJurisdictionId: "watchtower-frontier",
                    SharesWantedRecords: true,
                    ExtraditionEnabled: true),
            },
        };

        var mutated = RealContent with
        {
            Jurisdictions = new Dictionary<string, JurisdictionDefinition>(RealContent.Jurisdictions)
            {
                ["watchtower-frontier"] = brokenJurisdiction,
            },
        };

        var errors = CrimeJusticeContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("missing-faction", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("missing-region", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("missing-scene", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("missing-crime", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("missing-item", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("missing-npc", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("missing-skill", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("agreement with itself", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsCyclicMigrationRemaps()
    {
        var cyclicCrime = RealContent.Crimes["petty-theft"] with
        {
            Migrations = new[]
            {
                new CrimeMigrationDefinition(
                    FromVersion: 1,
                    ToVersion: 2,
                    CrimeIdRemaps: new Dictionary<string, string>
                    {
                        ["a"] = "b",
                        ["b"] = "a",
                    }),
            },
        };

        var mutated = RealContent with
        {
            Crimes = new Dictionary<string, CrimeDefinition>(RealContent.Crimes)
            {
                ["petty-theft"] = cyclicCrime,
            },
        };

        var errors = CrimeJusticeContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("cyclic remap detected", StringComparison.Ordinal));
    }

    private static string FindContentRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }
}
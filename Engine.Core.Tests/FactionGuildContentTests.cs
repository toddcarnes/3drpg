// <copyright file="FactionGuildContentTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Tests for Faction and Guild structured content loading and validation (#38).
/// </summary>
public sealed class FactionGuildContentTests
{
    private static readonly GameContent RealContent = new JsonContentLoader(FindContentRoot()).LoadAsync().GetAwaiter().GetResult();

    [Fact]
    public void RealContent_LoadsStarterFactionsAndGuilds_AndPassesValidation()
    {
        Assert.Contains("watch-guard", RealContent.Factions.Keys);
        Assert.Contains("goblin-raiders", RealContent.Factions.Keys);
        Assert.Contains("frontier-explorers-guild", RealContent.Factions.Keys);

        var factionErrors = FactionGuildContentValidator.Validate(RealContent);
        Assert.Empty(factionErrors);

        var dialogueQuestErrors = DialogueQuestContentValidator.Validate(RealContent);
        Assert.Empty(dialogueQuestErrors);
    }

    [Fact]
    public void ResolveMigratedFactionId_AndRankId_RemapRenamedIds()
    {
        var resolvedFaction = FactionGuildContentValidator.ResolveMigratedFactionId("frontier-watch", RealContent.Factions.Values);
        Assert.Equal("watch-guard", resolvedFaction);

        var unchangedFaction = FactionGuildContentValidator.ResolveMigratedFactionId("watch-guard", RealContent.Factions.Values);
        Assert.Equal("watch-guard", unchangedFaction);

        var factionWithRankMigration = RealContent.Factions["watch-guard"] with
        {
            Version = 3,
            Migrations = new[]
            {
                new FactionMigrationDefinition(
                    FromVersion: 1,
                    ToVersion: 2,
                    RankIdRemaps: new Dictionary<string, string> { ["recruit"] = "auxiliary" }),
                new FactionMigrationDefinition(
                    FromVersion: 2,
                    ToVersion: 3,
                    RankIdRemaps: new Dictionary<string, string> { ["auxiliary"] = "warden" }),
            },
        };

        Assert.Equal("warden", FactionGuildContentValidator.ResolveMigratedRankId("recruit", factionWithRankMigration));
    }

    [Fact]
    public void Validator_RejectsOverlappingOrGappedReputationTiers_AndWorldStateMismatch()
    {
        var brokenWatch = RealContent.Factions["watch-guard"] with
        {
            ReputationScale = new FactionReputationScaleDefinition(
                MinValue: -50,
                MaxValue: 100,
                DefaultValue: 5,
                Tiers: new[]
                {
                    new FactionReputationTierDefinition("low", "Low", -50, 0, NpcAttitude.Hostile),
                    new FactionReputationTierDefinition("overlap", "Overlap", 0, 40, NpcAttitude.Indifferent),
                    new FactionReputationTierDefinition("gapped", "Gapped", 50, 100, NpcAttitude.Friendly),
                }),
        };

        var mutated = WithFactions(RealContent, new Dictionary<string, FactionDefinition>(RealContent.Factions)
        {
            ["watch-guard"] = brokenWatch,
        });

        var errors = FactionGuildContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("conflicts with WorldStates faction", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("overlaps tier", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("gap between tier", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsBrokenRankLadder_AndInvalidPrivilegeReferences()
    {
        var guild = RealContent.Factions["frontier-explorers-guild"];
        var brokenGuild = guild with
        {
            Membership = guild.Membership! with
            {
                Ranks = new[]
                {
                    new FactionRankDefinition(
                        Id: "rank-one",
                        Name: "Rank One",
                        Order: 1,
                        MinReputation: 30,
                        DemotionReputationThreshold: 40,
                        Privileges: new FactionRankPrivilegesDefinition(
                            UnlockedServiceIds: new[] { "missing-service" },
                            GrantedItemIds: new[] { "missing-item" },
                            GrantedSpellIds: new[] { "missing-spell" })),
                    new FactionRankDefinition(
                        Id: "rank-two",
                        Name: "Rank Two",
                        Order: 2,
                        MinReputation: 10),
                },
            },
        };

        var mutated = WithFactions(RealContent, new Dictionary<string, FactionDefinition>(RealContent.Factions)
        {
            ["frontier-explorers-guild"] = brokenGuild,
        });

        var errors = FactionGuildContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("demotionReputationThreshold", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown service 'missing-service'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown item 'missing-item'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown spell 'missing-spell'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("must be >= previous rank", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsAsymmetricRelations_SelfRelations_AndInvalidPropagationBounds()
    {
        var brokenRaiders = RealContent.Factions["goblin-raiders"] with
        {
            Relations = new[]
            {
                new FactionRelationDefinition("goblin-raiders", FactionRelationType.Ally, 0.5),
                new FactionRelationDefinition("watch-guard", FactionRelationType.Friendly, 1.5, Symmetric: true, MaxPropagationDepth: 5),
                new FactionRelationDefinition("frontier-explorers-guild", FactionRelationType.Hostile, -0.25, Symmetric: true, PropagationFilter: FactionPropagationFilter.None),
            },
        };

        var mutated = WithFactions(RealContent, new Dictionary<string, FactionDefinition>(RealContent.Factions)
        {
            ["goblin-raiders"] = brokenRaiders,
        });

        var errors = FactionGuildContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("cannot declare a relation with itself", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("propagationCoefficient", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("maxPropagationDepth", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("expects reciprocal", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("propagationFilter is None", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsInvalidDeeds_EmbeddedConditions_AndCircularMigrations()
    {
        var brokenWatch = RealContent.Factions["watch-guard"] with
        {
            Version = 2,
            Deeds = new[]
            {
                new FactionDeedDefinition(
                    Id: "bad-deed",
                    Name: "Bad Deed",
                    ReputationDelta: 0,
                    Scope: FactionDeedScope.Actor,
                    VisibilityMode: FactionDeedVisibilityMode.Public,
                    AttributionMode: FactionDeedAttributionMode.Known,
                    RumorDelayMinutes: 30,
                    Condition: new ConditionExpression(ConditionKind.Flag, Key: "watchtower.nonexistent_flag", BoolValue: true)),
            },
            Migrations = new[]
            {
                new FactionMigrationDefinition(
                    FromVersion: 1,
                    ToVersion: 2,
                    FactionIdRemaps: new Dictionary<string, string>
                    {
                        ["old-a"] = "old-b",
                        ["old-b"] = "old-a",
                    }),
            },
        };

        var mutated = WithFactions(RealContent, new Dictionary<string, FactionDefinition>(RealContent.Factions)
        {
            ["watch-guard"] = brokenWatch,
        });

        var errors = FactionGuildContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("reputationDelta must be non-zero", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("rumorDelayMinutes is only valid when visibilityMode is Rumor", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("undeclared world flag 'watchtower.nonexistent_flag'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("circular migration remap", StringComparison.Ordinal));
    }

    private static GameContent WithFactions(GameContent source, IReadOnlyDictionary<string, FactionDefinition> factions) =>
        source with { Factions = factions };

    private static string FindContentRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Content");
            if (Directory.Exists(Path.Combine(candidate, "Factions")) ||
                Directory.Exists(Path.Combine(candidate, "Base")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content/Factions directory.");
    }
}
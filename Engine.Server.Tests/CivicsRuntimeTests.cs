// <copyright file="CivicsRuntimeTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Verifies SessionWorldRuntime procedural-world civics wiring: generated-only active factions,
/// lazy settlement jurisdiction/economy caching, and unchanged static campaign behavior.
/// </summary>
public sealed class CivicsRuntimeTests
{
    private static readonly Lazy<GameContent> ProceduralContent = new(LoadProceduralContent);

    private static GameContent LoadProceduralContent()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(candidate, "Base"), isBuiltIn: true);
                var proceduralPack = ContentPackLoader.ReadDescriptor(
                    Path.Combine(candidate, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId),
                    isBuiltIn: true);
                var composed = ContentPackLoader.Compose(new[] { basePack, proceduralPack }, validateDomainRules: true);
                if (!composed.Success || composed.Content is null)
                {
                    throw new InvalidOperationException(string.Join("; ", composed.Errors.Select(e => e.Message)));
                }

                return composed.Content;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }

    private static (OverlandMap Map, WorldCivics Civics) BuildWorld(ulong seed = 424242UL)
    {
        var content = ProceduralContent.Value;
        var map = OverlandGenerator.Generate(
            seed,
            content,
            "wilds-borderlands",
            new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.85));
        var civics = CivicsGenerator.GenerateWorldCivics(seed, map, content);
        return (map, civics);
    }

    [Fact]
    public void CreateForProceduralWorld_SeedsGeneratedOnlyActiveFactionsAndJurisdictions()
    {
        var content = ProceduralContent.Value;
        var (map, civics) = BuildWorld();
        var runtime = SessionWorldRuntime.CreateForProceduralWorld(content, civics);

        Assert.Same(civics, runtime.GeneratedCivics);
        Assert.Equal(civics.Factions.Count, runtime.ActiveFactions.Count);
        Assert.Empty(runtime.ActiveJurisdictions);
        Assert.Equal(civics.Factions.Count, runtime.FactionReputations.Count);
        Assert.DoesNotContain("wilds-wardens", runtime.ActiveFactions.Keys);
        Assert.DoesNotContain("wilds-wardens", runtime.FactionReputations.Keys);
        Assert.DoesNotContain("frontier-common-law", runtime.Jurisdictions.Keys);

        foreach (var faction in civics.Factions)
        {
            Assert.Contains(faction.Id, runtime.ActiveFactions.Keys);
            Assert.True(runtime.FactionReputations.ContainsKey(faction.Id));
            var expectedInitial = faction.Definition.ReputationScale?.StartingValue ?? faction.Definition.ReputationScale?.DefaultValue ?? 0;
            Assert.Equal(expectedInitial, runtime.FactionReputations[faction.Id]);
            Assert.Same(faction.Definition, runtime.FindFaction(faction.Id));
        }

        // Static pack factions remain resolvable by id as content fallback without being active.
        Assert.NotNull(runtime.FindFaction("wilds-wardens", content));
        Assert.DoesNotContain("wilds-wardens", runtime.ActiveFactions.Keys);
        Assert.NotNull(map.StartingSiteId);
    }

    [Fact]
    public void GetOrGenerateSettlementCivics_LazilyCachesJurisdictionAndEconomy()
    {
        var content = ProceduralContent.Value;
        var (map, civics) = BuildWorld();
        var runtime = SessionWorldRuntime.CreateForProceduralWorld(content, civics);
        var startingSite = map.GetStartingSite();

        Assert.False(runtime.TryGetSettlementCivics(startingSite.SiteId, out _));
        Assert.Null(runtime.GetJurisdictionForSite(startingSite.SiteId));
        Assert.Null(runtime.GetEconomyPolicyForSite(startingSite.SiteId));

        var first = runtime.GetOrGenerateSettlementCivics(startingSite, content, isStartingSite: true);
        var second = runtime.GetOrGenerateSettlementCivics(startingSite, content, isStartingSite: true);
        Assert.Same(first, second);
        Assert.Equal($"civic-jurisdiction-{startingSite.SiteId}", first.Jurisdiction.Id);
        Assert.Equal($"civic-economy-{startingSite.SiteId}", first.EconomyPolicy.Id);
        Assert.True(runtime.TryGetSettlementCivics(startingSite.SiteId, out var cached));
        Assert.Same(first, cached);
        Assert.Same(first.Jurisdiction, runtime.GetJurisdictionForSite(startingSite.SiteId));
        Assert.Same(first.EconomyPolicy, runtime.GetEconomyPolicyForSite(startingSite.SiteId));
        Assert.Contains(first.Jurisdiction.Id, runtime.ActiveJurisdictions.Keys);
        Assert.Equal((0, 0), runtime.Jurisdictions[first.Jurisdiction.Id]);
        Assert.Contains(first.ControllingFactionId, runtime.FactionReputations.Keys);

        var startingArch = content.FactionArchetypes[first.ControllingFactionArchetypeId];
        Assert.Contains(startingArch.Category, new[] { FactionCategory.Militia, FactionCategory.Town, FactionCategory.City, FactionCategory.Region });
    }

    [Fact]
    public void Create_StaticCampaign_KeepsExistingStaticFactionsAndJurisdictionsBehavior()
    {
        var content = ProceduralContent.Value;
        var runtime = SessionWorldRuntime.Create(content);
        Assert.Null(runtime.GeneratedCivics);
        Assert.Equal(content.Factions.Count, runtime.ActiveFactions.Count);
        Assert.Equal(content.Jurisdictions.Count, runtime.ActiveJurisdictions.Count);
        Assert.Contains("wilds-wardens", runtime.ActiveFactions.Keys);
        Assert.Contains("frontier-common-law", runtime.ActiveJurisdictions.Keys);
        Assert.Throws<InvalidOperationException>(() =>
            runtime.GetOrGenerateSettlementCivics(
                new OverlandSite("s1", "Test", "t", ProceduralSiteKind.Settlement, "wilds-borderlands", "grassy-plains", 0, 0, 2, 1, true, true),
                content));
    }
}

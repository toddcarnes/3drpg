// <copyright file="CivicsGeneratorTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Pure deterministic tests for <see cref="CivicsGenerator"/>, civics archetypes, compatibility
/// constraints, and <see cref="WorldGenerationOptions"/> faction count overrides.
/// </summary>
public sealed class CivicsGeneratorTests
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

    private static OverlandMap BuildMap(ulong seed, WorldGenerationOptions options, string themeId = "wilds-borderlands")
        => OverlandGenerator.Generate(seed, ProceduralContent.Value, themeId, options);

    private static IEnumerable<OverlandSite> Settlements(OverlandMap map)
        => map.Sites.Values.Where(s => s.IsSettlement).OrderBy(s => s.SiteId, StringComparer.Ordinal);

    private static string Snapshot(object value) => Newtonsoft.Json.JsonConvert.SerializeObject(value);

    [Fact]
    public void WorldGenerationOptions_FactionCountDefaultsScaleWithWorldSizeAndOverrideClamps()
    {
        Assert.Equal(3, WorldGenerationOptions.GetDefaultFactionCount(WorldSize.Small));
        Assert.Equal(4, WorldGenerationOptions.GetDefaultFactionCount(WorldSize.Medium));
        Assert.Equal(6, WorldGenerationOptions.GetDefaultFactionCount(WorldSize.Large));
        Assert.Equal(8, WorldGenerationOptions.GetDefaultFactionCount(WorldSize.ExtraLarge));
        Assert.Equal(10, WorldGenerationOptions.GetDefaultFactionCount(WorldSize.Giant));

        Assert.Equal(3, new WorldGenerationOptions(Size: WorldSize.Small).GetEffectiveFactionCount());
        Assert.Equal(12, new WorldGenerationOptions(Size: WorldSize.Small, FactionCount: 50).Normalize().GetEffectiveFactionCount());
        Assert.Equal(2, new WorldGenerationOptions(Size: WorldSize.Giant, FactionCount: 1).Normalize().GetEffectiveFactionCount());
        Assert.Equal(7, new WorldGenerationOptions(Size: WorldSize.Medium, FactionCount: 7).GetEffectiveFactionCount());
        Assert.Null(new WorldGenerationOptions(Size: WorldSize.Medium).Normalize().FactionCount);
    }

    [Fact]
    public void GenerateWorldCivics_IsDeterministicAndHonorsCountOverrides()
    {
        var content = ProceduralContent.Value;
        var small = BuildMap(424242UL, new WorldGenerationOptions(Size: WorldSize.Small));
        var first = CivicsGenerator.GenerateWorldCivics(424242UL, small, content);
        var second = CivicsGenerator.GenerateWorldCivics(424242UL, small, content);
        Assert.Equal(first.EffectiveFactionCount, second.EffectiveFactionCount);
        Assert.Equal(first.Factions.Count, second.Factions.Count);
        Assert.Equal(3, first.Factions.Count);
        for (var i = 0; i < first.Factions.Count; i++)
        {
            Assert.Equal(first.Factions[i].ArchetypeId, second.Factions[i].ArchetypeId);
            Assert.Equal(Snapshot(first.Factions[i].Definition), Snapshot(second.Factions[i].Definition));
        }

        var twelve = BuildMap(424242UL, new WorldGenerationOptions(Size: WorldSize.Small, FactionCount: 12));
        var twelveCivics = CivicsGenerator.GenerateWorldCivics(424242UL, twelve, content);
        Assert.Equal(12, twelveCivics.EffectiveFactionCount);
        Assert.Equal(12, twelveCivics.Factions.Count);

        var two = BuildMap(424242UL, new WorldGenerationOptions(Size: WorldSize.Giant, FactionCount: 2));
        var twoCivics = CivicsGenerator.GenerateWorldCivics(424242UL, two, content);
        Assert.Equal(2, twoCivics.Factions.Count);
    }

    [Fact]
    public void GenerateWorldCivics_RosterHasUniqueIdentityAuthorityAndSymmetricRelations()
    {
        var content = ProceduralContent.Value;
        var map = BuildMap(987654UL, new WorldGenerationOptions(Size: WorldSize.Medium, SettlementDensity: 0.8));
        var civics = CivicsGenerator.GenerateWorldCivics(987654UL, map, content);

        Assert.Equal(4, civics.Factions.Count);
        Assert.Equal(civics.Factions.Count, civics.Factions.Select(f => f.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(civics.Factions.Count, civics.Factions.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var authorityCategories = new[] { FactionCategory.Militia, FactionCategory.Town, FactionCategory.City, FactionCategory.Region };
        Assert.Contains(civics.Factions, f => authorityCategories.Contains(f.Definition.Category));

        var byId = civics.Factions.ToDictionary(f => f.Id, StringComparer.OrdinalIgnoreCase);
        var nonNeutral = 0;
        foreach (var faction in civics.Factions)
        {
            Assert.StartsWith("civic-faction-", faction.Id, StringComparison.Ordinal);
            Assert.Contains("procedural", faction.Definition.Tags!);
            Assert.Contains($"archetype-{faction.ArchetypeId}", faction.Definition.Tags!);
            Assert.Contains(faction.Definition.Tags!, t => t.StartsWith("alignment-", StringComparison.Ordinal));

            var relations = faction.Definition.Relations ?? Array.Empty<FactionRelationDefinition>();
            Assert.Equal(civics.Factions.Count - 1, relations.Count);
            foreach (var relation in relations)
            {
                Assert.True(byId.ContainsKey(relation.TargetFactionId));
                var reverse = byId[relation.TargetFactionId].Definition.Relations!
                    .Single(r => string.Equals(r.TargetFactionId, faction.Id, StringComparison.OrdinalIgnoreCase));
                Assert.Equal(relation.RelationType, reverse.RelationType);
                Assert.Equal(relation.PropagationCoefficient, reverse.PropagationCoefficient);
                Assert.Equal(1, relation.MaxPropagationDepth);
                Assert.Equal(FactionPropagationFilter.All, relation.PropagationFilter);
                if (relation.RelationType != FactionRelationType.Neutral)
                {
                    nonNeutral++;
                }
            }
        }

        Assert.True(nonNeutral > 0);
    }

    [Fact]
    public void GenerateSettlementCivics_IsDeterministicAndSatisfiesContentConstraints()
    {
        var content = ProceduralContent.Value;
        var options = new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.8);
        var map = BuildMap(13579UL, options);
        var world = CivicsGenerator.GenerateWorldCivics(13579UL, map, content);
        var settlements = Settlements(map).ToList();
        Assert.NotEmpty(settlements);

        var byId = world.Factions.ToDictionary(f => f.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var site in settlements)
        {
            var isStarting = string.Equals(site.SiteId, map.StartingSiteId, StringComparison.OrdinalIgnoreCase);
            var first = CivicsGenerator.GenerateSettlementCivics(world, site, content, isStarting);
            var second = CivicsGenerator.GenerateSettlementCivics(world, site, content, isStarting);
            Assert.Equal(Snapshot(first), Snapshot(second));

            Assert.True(byId.ContainsKey(first.ControllingFactionId));
            Assert.Equal($"civic-jurisdiction-{site.SiteId}", first.Jurisdiction.Id);
            Assert.Equal(first.ControllingFactionId, first.Jurisdiction.ControllingFactionId);
            Assert.Equal(new[] { $"scene-{site.SiteId}" }, first.Jurisdiction.SceneIds);
            Assert.Equal(content.Crimes.Count, first.Jurisdiction.LegalCode.Count);
            Assert.Equal(content.Crimes.Keys.OrderBy(k => k, StringComparer.Ordinal), first.Jurisdiction.LegalCode.Select(l => l.CrimeId));

            foreach (var authority in first.Jurisdiction.Authorities ?? Array.Empty<AuthorityGuardTemplateDefinition>())
            {
                Assert.True(authority.MonsterTemplateId is null || content.Monsters.ContainsKey(authority.MonsterTemplateId));
                Assert.Equal(new[] { $"scene-{site.SiteId}" }, authority.PatrolSceneIds);
            }

            var jurisdictionArch = content.JurisdictionArchetypes[first.JurisdictionArchetypeId];
            var controllerArch = content.FactionArchetypes[first.ControllingFactionArchetypeId];
            if (jurisdictionArch.EligibleFactionCategories is { Count: > 0 })
            {
                Assert.Contains(controllerArch.Category, jurisdictionArch.EligibleFactionCategories);
            }

            if (jurisdictionArch.ExcludedFactionCategories is { Count: > 0 })
            {
                Assert.DoesNotContain(controllerArch.Category, jurisdictionArch.ExcludedFactionCategories);
            }

            if (isStarting)
            {
                Assert.Contains(controllerArch.Category, new[] { FactionCategory.Militia, FactionCategory.Town, FactionCategory.City, FactionCategory.Region });
            }

            Assert.Equal($"civic-economy-{site.SiteId}", first.EconomyPolicy.Id);
            Assert.False(first.EconomyPolicy.IsDefault);
            Assert.NotNull(first.EconomyPolicy.Settings);
            Assert.InRange(first.EconomyPolicy.RestockIntervalHoursMultiplier, 0.25, 5.0);
            Assert.InRange(first.EconomyPolicy.ServiceTierShift, -3, 3);
            foreach (var modifier in first.EconomyPolicy.PriceModifiers ?? Array.Empty<PriceModifierRuleDefinition>())
            {
                foreach (var id in modifier.FactionIds ?? Array.Empty<string>())
                {
                    Assert.DoesNotContain("{", id, StringComparison.Ordinal);
                }

                foreach (var id in modifier.RegionIds ?? Array.Empty<string>())
                {
                    Assert.DoesNotContain("{", id, StringComparison.Ordinal);
                }
            }

            var economyArch = content.EconomyArchetypes[first.EconomyArchetypeId];
            if (economyArch.EligibleFactionCategories is { Count: > 0 })
            {
                Assert.Contains(controllerArch.Category, economyArch.EligibleFactionCategories);
            }

            if (economyArch.ExcludedFactionCategories is { Count: > 0 })
            {
                Assert.DoesNotContain(controllerArch.Category, economyArch.ExcludedFactionCategories);
            }

            if (economyArch.EligibleJurisdictionArchetypeIds is { Count: > 0 })
            {
                Assert.Contains(first.JurisdictionArchetypeId, economyArch.EligibleJurisdictionArchetypeIds);
            }

            if (economyArch.ExcludedJurisdictionArchetypeIds is { Count: > 0 })
            {
                Assert.DoesNotContain(first.JurisdictionArchetypeId, economyArch.ExcludedJurisdictionArchetypeIds);
            }
        }
    }

    [Fact]
    public void SettlementCivics_CompatibilityAndAffinitiesHoldAcrossSeeds()
    {
        var content = ProceduralContent.Value;
        var militiaResults = new List<bool>();
        var otherResults = new List<bool>();
        var smugglersSeen = 0;

        for (ulong seed = 1; seed <= 30; seed++)
        {
            var map = BuildMap(seed, new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.85));
            var world = CivicsGenerator.GenerateWorldCivics(seed, map, content);
            foreach (var site in Settlements(map))
            {
                var civics = CivicsGenerator.GenerateSettlementCivics(
                    world,
                    site,
                    content,
                    string.Equals(site.SiteId, map.StartingSiteId, StringComparison.OrdinalIgnoreCase));
                var controllerArch = content.FactionArchetypes[civics.ControllingFactionArchetypeId];
                var jurArch = content.JurisdictionArchetypes[civics.JurisdictionArchetypeId];
                var econArch = content.EconomyArchetypes[civics.EconomyArchetypeId];

                // Hard incompatibilities never co-occur.
                if (jurArch.ExcludedFactionCategories is { Count: > 0 })
                {
                    Assert.DoesNotContain(controllerArch.Category, jurArch.ExcludedFactionCategories);
                }

                if (econArch.ExcludedFactionCategories is { Count: > 0 })
                {
                    Assert.DoesNotContain(controllerArch.Category, econArch.ExcludedFactionCategories);
                }

                if (econArch.ExcludedJurisdictionArchetypeIds is { Count: > 0 })
                {
                    Assert.DoesNotContain(civics.JurisdictionArchetypeId, econArch.ExcludedJurisdictionArchetypeIds);
                }

                // Market archetypes require a compatible jurisdiction/controller.
                if (string.Equals(civics.EconomyArchetypeId, "smugglers-market", StringComparison.Ordinal))
                {
                    smugglersSeen++;
                    Assert.Contains(civics.JurisdictionArchetypeId, new[] { "free-port-charter", "outlaw-camp-code" });
                    Assert.Contains(controllerArch.Category, new[] { FactionCategory.CriminalOrganization, FactionCategory.MerchantLeague, FactionCategory.City });
                }

                if (string.Equals(civics.JurisdictionArchetypeId, "outlaw-camp-code", StringComparison.Ordinal))
                {
                    Assert.Contains(controllerArch.Category, new[] { FactionCategory.CriminalOrganization, FactionCategory.Cult, FactionCategory.Tribe });
                }

                if (string.Equals(civics.JurisdictionArchetypeId, "temple-ordinance", StringComparison.Ordinal))
                {
                    Assert.DoesNotContain(controllerArch.Category, new[] { FactionCategory.CriminalOrganization, FactionCategory.Cult, FactionCategory.Tribe });
                }

                var isMartial = string.Equals(civics.JurisdictionArchetypeId, "martial-watch-law", StringComparison.Ordinal);
                if (string.Equals(civics.ControllingFactionArchetypeId, "frontier-militia", StringComparison.Ordinal))
                {
                    militiaResults.Add(isMartial);
                }
                else
                {
                    otherResults.Add(isMartial);
                }
            }
        }

        Assert.NotEmpty(militiaResults);
        Assert.NotEmpty(otherResults);
        Assert.True(smugglersSeen > 0);
        var militiaRate = militiaResults.Count(x => x) / (double)militiaResults.Count;
        var otherRate = otherResults.Count(x => x) / (double)otherResults.Count;
        Assert.True(militiaRate > otherRate, $"Expected frontier-militia to favor martial-watch-law ({militiaRate:P1} vs {otherRate:P1}).");
    }

    [Fact]
    public void EconomyPolicy_ResolvesTokensAndArchetypeDeltas()
    {
        var content = ProceduralContent.Value;
        EconomyPolicyDefinition? smugglerPolicy = null;
        string? smugglerController = null;
        EconomyPolicyDefinition? frozenPolicy = null;

        for (ulong seed = 1; seed <= 60 && (smugglerPolicy is null || frozenPolicy is null); seed++)
        {
            var wildsMap = BuildMap(seed, new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.85));
            var wildsWorld = CivicsGenerator.GenerateWorldCivics(seed, wildsMap, content);
            foreach (var site in Settlements(wildsMap))
            {
                var civics = CivicsGenerator.GenerateSettlementCivics(wildsWorld, site, content);
                if (smugglerPolicy is null && string.Equals(civics.EconomyArchetypeId, "smugglers-market", StringComparison.Ordinal))
                {
                    smugglerPolicy = civics.EconomyPolicy;
                    smugglerController = civics.ControllingFactionId;
                }
            }

            var frostMap = BuildMap(seed, new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.85), "frostbound-reaches");
            var frostWorld = CivicsGenerator.GenerateWorldCivics(seed, frostMap, content);
            foreach (var site in Settlements(frostMap))
            {
                var civics = CivicsGenerator.GenerateSettlementCivics(frostWorld, site, content);
                if (frozenPolicy is null && string.Equals(civics.EconomyArchetypeId, "frozen-outpost", StringComparison.Ordinal))
                {
                    frozenPolicy = civics.EconomyPolicy;
                }
            }
        }

        Assert.NotNull(smugglerPolicy);
        Assert.False(smugglerPolicy!.Settings.AllowFenceLaundering == false);
        Assert.False(smugglerPolicy.Settings.EnforceContrabandConfiscation);
        var tokenRule = smugglerPolicy.PriceModifiers!.Single(m => string.Equals(m.Id, "contraband-deal", StringComparison.Ordinal));
        Assert.Equal(smugglerController, Assert.Single(tokenRule.FactionIds!));

        Assert.NotNull(frozenPolicy);
        Assert.All(frozenPolicy!.SpellcastingServiceTable!, tier => Assert.True(tier.SpellLevel <= 1));
        Assert.Equal(2.0, frozenPolicy.RestockIntervalHoursMultiplier);
        Assert.Equal(-1, frozenPolicy.ServiceTierShift);
        Assert.NotNull(frozenPolicy.AttitudePriceModifiers);
    }
}

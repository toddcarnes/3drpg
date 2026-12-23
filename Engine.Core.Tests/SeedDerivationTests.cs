// <copyright file="SeedDerivationTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Rules;
using Xunit;

public sealed class SeedDerivationTests
{
    [Fact]
    public void DeriveSeed_SameInputs_ProducesIdenticalDeterministicSeed()
    {
        var first = SeedDerivation.DeriveSeed(42UL, "site/ruins-01/layout", attempt: 0);
        var second = SeedDerivation.DeriveSeed(42UL, "site/ruins-01/layout", attempt: 0);

        Assert.Equal(first, second);
    }

    [Fact]
    public void DeriveSeed_DifferentWorldSeedScopeOrAttempt_ProducesDistinctSeeds()
    {
        var baseSeed = SeedDerivation.DeriveSeed(100UL, "site/alpha/layout", 0);
        var diffWorld = SeedDerivation.DeriveSeed(101UL, "site/alpha/layout", 0);
        var diffScope = SeedDerivation.DeriveSeed(100UL, "site/beta/layout", 0);
        var diffAttempt = SeedDerivation.DeriveSeed(100UL, "site/alpha/layout", 1);

        Assert.NotEqual(baseSeed, diffWorld);
        Assert.NotEqual(baseSeed, diffScope);
        Assert.NotEqual(baseSeed, diffAttempt);
        Assert.NotEqual(diffScope, diffAttempt);
    }

    [Fact]
    public void DeriveRng_OrderInvariance_GeneratingSiteBBeforeSiteAProducesIdenticalSiteA()
    {
        const ulong worldSeed = 987654321UL;

        // Order 1: A then B
        var rngA1 = SeedDerivation.DeriveRng(worldSeed, SeedDerivation.SiteScope("alpha", "layout"));
        var (rollA1, _) = rngA1.NextInt(1, 100000);
        var rngB1 = SeedDerivation.DeriveRng(worldSeed, SeedDerivation.SiteScope("beta", "layout"));
        var (rollB1, _) = rngB1.NextInt(1, 100000);

        // Order 2: B then A
        var rngB2 = SeedDerivation.DeriveRng(worldSeed, SeedDerivation.SiteScope("beta", "layout"));
        var (rollB2, _) = rngB2.NextInt(1, 100000);
        var rngA2 = SeedDerivation.DeriveRng(worldSeed, SeedDerivation.SiteScope("alpha", "layout"));
        var (rollA2, _) = rngA2.NextInt(1, 100000);

        Assert.Equal(rollA1, rollA2);
        Assert.Equal(rollB1, rollB2);
        Assert.Equal(0UL, rngA1.Counter);
    }

    [Fact]
    public void ScopeBuilders_ProduceCanonicalSlashDelimitedPaths()
    {
        Assert.Equal("world/overland", SeedDerivation.OverlandScope());
        Assert.Equal("chunk/3,-2", SeedDerivation.ChunkScope(3, -2));
        Assert.Equal("site/sunken-keep/layout", SeedDerivation.SiteScope("sunken-keep", "layout"));
        Assert.Equal("quest/bounty-01", SeedDerivation.QuestScope("bounty-01"));
    }

    [Fact]
    public void DeriveSeed_InvalidScopeOrNegativeAttempt_Throws()
    {
        Assert.Throws<ArgumentException>(() => SeedDerivation.DeriveSeed(1UL, string.Empty));
        Assert.Throws<ArgumentException>(() => SeedDerivation.DeriveSeed(1UL, "   "));
        Assert.Throws<ArgumentOutOfRangeException>(() => SeedDerivation.DeriveSeed(1UL, "world/overland", attempt: -1));
    }
}

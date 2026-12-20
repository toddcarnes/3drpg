// <copyright file="ContentPackLoaderTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using System.IO.Compression;
using Engine.Core.Content;
using Xunit;

/// <summary>Tests for unified Content Pack discovery, SemVer checks, 3-tier load order, core protection, and .3drpgpack archives.</summary>
public sealed class ContentPackLoaderTests : IDisposable
{
    private readonly string tempDir;

    /// <summary>Initializes a new instance of the <see cref="ContentPackLoaderTests"/> class.</summary>
    public ContentPackLoaderTests()
    {
        this.tempDir = Path.Combine(Path.GetTempPath(), $"3drpg-pack-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(this.tempDir);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(this.tempDir))
        {
            Directory.Delete(this.tempDir, recursive: true);
        }
    }

    [Fact]
    public void SemVer_ParsesAndEvaluatesRanges()
    {
        Assert.True(SemVer.TryParse("1.2.3", out var v));
        Assert.True(v.Satisfies(">=1.0.0"));
        Assert.True(v.Satisfies("^1.0.0"));
        Assert.True(v.Satisfies("~1.2.0"));
        Assert.False(v.Satisfies("^2.0.0"));
        Assert.False(v.Satisfies("~1.3.0"));
        Assert.True(v.Satisfies("*"));
        Assert.False(SemVer.TryParse("not-a-version", out _));
    }

    [Fact]
    public void BuiltInPacks_DiscoverAndComposeCleanly()
    {
        var contentRoot = ResolveContentRoot();
        var packs = ContentPackLoader.DiscoverBuiltInPacks(contentRoot);
        Assert.Contains(packs, p => p.Id == CoreProtectedContent.DefaultBasePackId && p.Kind == PackKind.Base);
        Assert.Contains(packs, p => p.Id == CoreProtectedContent.DefaultStarterCampaignId && p.Kind == PackKind.Campaign);
        Assert.Contains(packs, p => p.Id == CoreProtectedContent.DefaultProceduralCampaignId && p.Kind == PackKind.Campaign);

        var basePack = packs.Single(p => p.Id == CoreProtectedContent.DefaultBasePackId);
        var watchtower = packs.Single(p => p.Id == CoreProtectedContent.DefaultStarterCampaignId);
        Assert.Equal(WorldMode.Authored, watchtower.Manifest.Campaign!.WorldMode);
        Assert.Equal("watchtower-village", watchtower.Manifest.Campaign.StartingSceneId);
        Assert.Equal("watchtower-world", watchtower.Manifest.Campaign.InitialWorldStateId);

        var composed = ContentPackLoader.Compose(new[] { basePack, watchtower }, validateDomainRules: true);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        Assert.NotNull(composed.Content);
        Assert.Contains("watchtower-village", composed.Content!.Scenes.Keys);
        Assert.Contains("collapsed-watchtower", composed.Content.Scenes.Keys);
        Assert.Empty(composed.Content.WorldgenThemes); // Standalone authored campaign: no procedural overworld!
    }

    [Fact]
    public void Compose_LastLoadedModWinsAndEmitsConflictWarning()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);

        var mod1Dir = Path.Combine(this.tempDir, "mod-one");
        var mod2Dir = Path.Combine(this.tempDir, "mod-two");
        Directory.CreateDirectory(Path.Combine(mod1Dir, "LightSources"));
        Directory.CreateDirectory(Path.Combine(mod2Dir, "LightSources"));

        File.WriteAllText(Path.Combine(mod1Dir, "pack.json"), """
            { "id": "mod-one", "name": "Mod One", "description": "Overrides torch", "kind": "mod", "version": "1.0.0", "dependencies": [{ "id": "base-srd", "versionRange": ">=1.0.0" }] }
            """);
        File.WriteAllText(Path.Combine(mod1Dir, "LightSources", "torch.json"), """
            { "id": "torch", "name": "Bright Torch", "description": "Mod 1 torch", "brightRadiusFeet": 30, "dimRadiusFeet": 30 }
            """);

        File.WriteAllText(Path.Combine(mod2Dir, "pack.json"), """
            { "id": "mod-two", "name": "Mod Two", "description": "Overrides torch again", "kind": "mod", "version": "1.0.0" }
            """);
        File.WriteAllText(Path.Combine(mod2Dir, "LightSources", "torch.json"), """
            { "id": "torch", "name": "Blazing Torch", "description": "Mod 2 torch", "brightRadiusFeet": 40, "dimRadiusFeet": 40 }
            """);

        var mod1 = ContentPackLoader.ReadDescriptor(mod1Dir);
        var mod2 = ContentPackLoader.ReadDescriptor(mod2Dir);

        var result = ContentPackLoader.Compose(new[] { basePack, mod1, mod2 }, validateDomainRules: false);
        Assert.True(result.Success, string.Join("; ", result.Errors.Select(e => e.Message)));
        Assert.Equal("Blazing Torch", result.Content!.LightSources["torch"].Name);
        Assert.Equal(40, result.Content.LightSources["torch"].BrightRadiusFeet);
        Assert.Contains(result.Warnings, w => w.RecordId == "torch" && w.OverriddenPackId == "base-srd" && w.OverridingPackId == "mod-one");
        Assert.Contains(result.Warnings, w => w.RecordId == "torch" && w.OverriddenPackId == "mod-one" && w.OverridingPackId == "mod-two");
    }

    [Fact]
    public void Compose_RejectsRemovingProtectedCoreSkillOrCondition()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);

        var badModDir = Path.Combine(this.tempDir, "bad-mod");
        Directory.CreateDirectory(badModDir);
        File.WriteAllText(Path.Combine(badModDir, "pack.json"), """
            {
              "id": "bad-mod",
              "name": "Bad Mod",
              "description": "Tries to remove core stealth skill",
              "kind": "mod",
              "version": "1.0.0",
              "removals": { "Skills": ["stealth"], "Conditions": ["poisoned"] }
            }
            """);

        var badMod = ContentPackLoader.ReadDescriptor(badModDir);
        var result = ContentPackLoader.Compose(new[] { basePack, badMod }, validateDomainRules: false);
        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Code == "protected_core_removal" && e.Message.Contains("stealth"));
        Assert.Contains(result.Errors, e => e.Code == "protected_core_removal" && e.Message.Contains("poisoned"));
    }

    [Fact]
    public void Archive_RoundTripsAndRejectsPathTraversal()
    {
        var modDir = Path.Combine(this.tempDir, "zip-mod");
        Directory.CreateDirectory(Path.Combine(modDir, "LightSources"));
        File.WriteAllText(Path.Combine(modDir, "pack.json"), """
            { "id": "zip-mod", "name": "Zip Mod", "description": "Packaged mod", "kind": "mod", "version": "1.1.0" }
            """);
        File.WriteAllText(Path.Combine(modDir, "LightSources", "sun-orb.json"), """
            { "id": "sun-orb", "name": "Sun Orb", "description": "Radiant orb", "brightRadiusFeet": 60, "dimRadiusFeet": 60 }
            """);

        var archivePath = Path.Combine(this.tempDir, "zip-mod.3drpgpack");
        ContentPackLoader.CreateArchiveFromDirectory(modDir, archivePath);
        Assert.Empty(ContentPackLoader.ValidateArchiveSafety(archivePath));

        var desc = ContentPackLoader.ReadDescriptor(archivePath);
        Assert.Equal("zip-mod", desc.Id);
        Assert.Equal(PackSourceKind.Archive, desc.SourceKind);

        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(ResolveContentRoot(), "Base"), isBuiltIn: true);
        var composed = ContentPackLoader.Compose(new[] { basePack, desc }, validateDomainRules: false);
        Assert.True(composed.Success);
        Assert.Contains("sun-orb", composed.Content!.LightSources.Keys);

        // Path traversal safety check
        var malicious = Path.Combine(this.tempDir, "evil.3drpgpack");
        using (var zip = ZipFile.Open(malicious, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry("../escape.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("pwned");
        }

        var errors = ContentPackLoader.ValidateArchiveSafety(malicious);
        Assert.Contains(errors, e => e.Code == "archive_path_traversal");
    }

    private static string ResolveContentRoot()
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

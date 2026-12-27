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
        Assert.Contains(packs, p => p.Id == CoreProtectedContent.TutorialCampaignId && p.Kind == PackKind.Campaign);
        Assert.Contains(packs, p => p.Id == CoreProtectedContent.DefaultProceduralCampaignId && p.Kind == PackKind.Campaign);

        Assert.Equal(CoreProtectedContent.DefaultProceduralCampaignId, CoreProtectedContent.DefaultCampaignId);
        var basePack = packs.Single(p => p.Id == CoreProtectedContent.DefaultBasePackId);
        var watchtower = packs.Single(p => p.Id == CoreProtectedContent.TutorialCampaignId);
        Assert.Equal(WorldMode.Authored, watchtower.Manifest.Campaign!.WorldMode);
        Assert.Equal("watchtower-village", watchtower.Manifest.Campaign.StartingSceneId);
        Assert.Equal("watchtower-world", watchtower.Manifest.Campaign.InitialWorldStateId);
        Assert.Equal("Watchtower Frontier Tutorial", watchtower.Manifest.Name);
        Assert.Contains("tutorial", watchtower.Manifest.Campaign.Tags ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        Assert.Contains("onboarding", watchtower.Manifest.Campaign.Tags ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        Assert.Equal(new[] { "watchtower-tutorial" }, watchtower.Manifest.Campaign.StartingQuestIds);

        var composed = ContentPackLoader.Compose(new[] { basePack, watchtower }, validateDomainRules: true);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        Assert.NotNull(composed.Content);
        Assert.Contains("watchtower-village", composed.Content!.Scenes.Keys);
        Assert.Contains("collapsed-watchtower", composed.Content.Scenes.Keys);
        Assert.Contains("watchtower-tutorial", composed.Content.Quests.Keys);
        Assert.Empty(composed.Content.WorldgenThemes); // Standalone authored campaign: no procedural overworld!
    }

    [Fact]
    public void Compose_RejectsUnknownStartingQuestId()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var watchtower = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.TutorialCampaignId), isBuiltIn: true);
        var broken = watchtower with
        {
            Manifest = watchtower.Manifest with
            {
                Campaign = watchtower.Manifest.Campaign! with { StartingQuestIds = new[] { "missing-tutorial-quest" } },
            },
        };

        var composed = ContentPackLoader.Compose(new[] { basePack, broken }, validateDomainRules: false);
        Assert.False(composed.Success);
        Assert.Contains(composed.Errors, error => error.Code == "missing_starting_quest" && error.Message.Contains("missing-tutorial-quest", StringComparison.Ordinal));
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
    public void Compose_OverridesAndRemovesNameCulturesThroughModLayering()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralPack = ContentPackLoader.ReadDescriptor(
            Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId),
            isBuiltIn: true);
        var modDir = Path.Combine(this.tempDir, "name-culture-mod");
        Directory.CreateDirectory(Path.Combine(modDir, "NameCultures"));
        File.WriteAllText(Path.Combine(modDir, "pack.json"), """
            {
              "id": "name-culture-mod",
              "name": "Name Culture Mod",
              "description": "Overrides and removes name cultures",
              "kind": "mod",
              "version": "1.0.0",
              "dependencies": [{ "id": "endless-frontier", "versionRange": ">=1.0.0" }],
              "removals": { "NameCultures": ["common-tongue"] }
            }
            """);
        File.WriteAllText(Path.Combine(modDir, "NameCultures", "frontier-settlers.json"), """
            {
              "id": "frontier-settlers",
              "name": "Modded Settlers",
              "description": "Overridden culture",
              "weight": 10,
              "tags": ["frontier", "settlers", "modded"],
              "themeTags": ["frontier", "borderlands"],
              "anyBiomeIds": [],
              "isFallback": false,
              "version": 1
            }
            """);

        var modPack = ContentPackLoader.ReadDescriptor(modDir);
        var composed = ContentPackLoader.Compose(new[] { basePack, proceduralPack, modPack }, validateDomainRules: false);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        Assert.Equal("Modded Settlers", composed.Content!.NameCultures["frontier-settlers"].Name);
        Assert.DoesNotContain("common-tongue", composed.Content.NameCultures.Keys);
        Assert.Contains(composed.Warnings, w => w.ContentType == "NameCultures" && w.RecordId == "frontier-settlers");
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

    [Fact]
    public void ReadDescriptor_RejectsModMetadataOnNonModPack()
    {
        var campaignDir = Path.Combine(this.tempDir, "bad-campaign");
        Directory.CreateDirectory(campaignDir);
        File.WriteAllText(Path.Combine(campaignDir, "pack.json"), """
            {
              "id": "bad-campaign",
              "name": "Bad Campaign",
              "description": "Campaign with mod block",
              "kind": "campaign",
              "version": "1.0.0",
              "campaign": { "worldMode": "authored" },
              "mod": { "compatibleWorldModes": ["authored"] }
            }
            """);

        Assert.Throws<InvalidDataException>(() => ContentPackLoader.ReadDescriptor(campaignDir));
    }

    [Fact]
    public void Compose_BlocksCampaignSpecificModInProceduralWorld()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralPack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId), isBuiltIn: true);
        var authoredPack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.TutorialCampaignId), isBuiltIn: true);

        var modDir = Path.Combine(this.tempDir, "watchtower-addon");
        Directory.CreateDirectory(modDir);
        File.WriteAllText(Path.Combine(modDir, "pack.json"), """
            {
              "id": "watchtower-addon",
              "name": "Watchtower Addon",
              "description": "Campaign-specific mod for Watchtower Frontier",
              "kind": "mod",
              "version": "1.0.0",
              "mod": {
                "targetCampaignIds": ["watchtower-frontier"]
              }
            }
            """);

        var mod = ContentPackLoader.ReadDescriptor(modDir);

        var procResult = ContentPackLoader.Compose(new[] { basePack, proceduralPack, mod }, validateDomainRules: false);
        Assert.False(procResult.Success);
        Assert.Contains(procResult.Errors, e => e.Code == "incompatible_mod_campaign" && e.PackId == "watchtower-addon");

        var authoredResult = ContentPackLoader.Compose(new[] { basePack, authoredPack, mod }, validateDomainRules: false);
        Assert.True(authoredResult.Success, string.Join("; ", authoredResult.Errors.Select(e => e.Message)));
    }

    [Fact]
    public void Compose_BlocksModWithIncompatibleWorldMode()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralPack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId), isBuiltIn: true);
        var authoredPack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.TutorialCampaignId), isBuiltIn: true);

        var authoredOnlyDir = Path.Combine(this.tempDir, "authored-only-mod");
        Directory.CreateDirectory(authoredOnlyDir);
        File.WriteAllText(Path.Combine(authoredOnlyDir, "pack.json"), """
            {
              "id": "authored-only-mod",
              "name": "Authored Only Mod",
              "description": "Only supports authored campaigns",
              "kind": "mod",
              "version": "1.0.0",
              "mod": {
                "compatibleWorldModes": ["authored"]
              }
            }
            """);

        var mod = ContentPackLoader.ReadDescriptor(authoredOnlyDir);

        var procResult = ContentPackLoader.Compose(new[] { basePack, proceduralPack, mod }, validateDomainRules: false);
        Assert.False(procResult.Success);
        Assert.Contains(procResult.Errors, e => e.Code == "incompatible_mod_world_mode" && e.PackId == "authored-only-mod");

        var authoredResult = ContentPackLoader.Compose(new[] { basePack, authoredPack, mod }, validateDomainRules: false);
        Assert.True(authoredResult.Success, string.Join("; ", authoredResult.Errors.Select(e => e.Message)));
    }

    [Fact]
    public void Compose_AllowsUniversalModInBothAuthoredAndProceduralWorlds()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralPack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId), isBuiltIn: true);
        var authoredPack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.TutorialCampaignId), isBuiltIn: true);

        var universalDir = Path.Combine(this.tempDir, "universal-gear");
        Directory.CreateDirectory(Path.Combine(universalDir, "LightSources"));
        File.WriteAllText(Path.Combine(universalDir, "pack.json"), """
            {
              "id": "universal-gear",
              "name": "Universal Gear",
              "description": "SRD-only universal mod",
              "kind": "mod",
              "version": "1.0.0",
              "dependencies": [{ "id": "base-srd", "versionRange": ">=1.0.0" }]
            }
            """);
        File.WriteAllText(Path.Combine(universalDir, "LightSources", "moon-lantern.json"), """
            { "id": "moon-lantern", "name": "Moon Lantern", "description": "Silver light", "brightRadiusFeet": 25, "dimRadiusFeet": 25 }
            """);

        var universalMod = ContentPackLoader.ReadDescriptor(universalDir);

        var procResult = ContentPackLoader.Compose(new[] { basePack, proceduralPack, universalMod }, validateDomainRules: false);
        Assert.True(procResult.Success, string.Join("; ", procResult.Errors.Select(e => e.Message)));
        Assert.Contains("moon-lantern", procResult.Content!.LightSources.Keys);

        var authoredResult = ContentPackLoader.Compose(new[] { basePack, authoredPack, universalMod }, validateDomainRules: false);
        Assert.True(authoredResult.Success, string.Join("; ", authoredResult.Errors.Select(e => e.Message)));
        Assert.Contains("moon-lantern", authoredResult.Content!.LightSources.Keys);
    }

    [Fact]
    public void CheckModCompatibility_DetectsTransitiveCampaignDependency()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralPack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId), isBuiltIn: true);
        var authoredPack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.TutorialCampaignId), isBuiltIn: true);

        var modADir = Path.Combine(this.tempDir, "mod-a");
        Directory.CreateDirectory(modADir);
        File.WriteAllText(Path.Combine(modADir, "pack.json"), """
            {
              "id": "mod-a",
              "name": "Mod A",
              "description": "Depends on watchtower-frontier",
              "kind": "mod",
              "version": "1.0.0",
              "dependencies": [{ "id": "watchtower-frontier" }]
            }
            """);

        var modBDir = Path.Combine(this.tempDir, "mod-b");
        Directory.CreateDirectory(modBDir);
        File.WriteAllText(Path.Combine(modBDir, "pack.json"), """
            {
              "id": "mod-b",
              "name": "Mod B",
              "description": "Depends on Mod A",
              "kind": "mod",
              "version": "1.0.0",
              "dependencies": [{ "id": "mod-a" }]
            }
            """);

        var modA = ContentPackLoader.ReadDescriptor(modADir);
        var modB = ContentPackLoader.ReadDescriptor(modBDir);
        var known = new Dictionary<string, PackDescriptor>(StringComparer.Ordinal)
        {
            [basePack.Id] = basePack,
            [authoredPack.Id] = authoredPack,
            [proceduralPack.Id] = proceduralPack,
            [modA.Id] = modA,
            [modB.Id] = modB,
        };

        var procCompat = ContentPackLoader.CheckModCompatibility(modB, proceduralPack, known);
        Assert.False(procCompat.IsCompatible);
        Assert.Equal("incompatible_mod_campaign", procCompat.ErrorCode);

        var authoredCompat = ContentPackLoader.CheckModCompatibility(modB, authoredPack, known);
        Assert.True(authoredCompat.IsCompatible);
    }

    [Fact]
    public void BuiltInExampleMod_ComposesOverBaseInAuthoredAndProceduralWorlds()
    {
        var contentRoot = ResolveContentRoot();
        var packs = ContentPackLoader.DiscoverBuiltInPacks(contentRoot);
        var basePack = packs.Single(p => p.Id == CoreProtectedContent.DefaultBasePackId);
        var exampleMod = packs.Single(p => p.Id == "example-hearthfire-charm");
        Assert.Equal(PackKind.Mod, exampleMod.Kind);
        Assert.Contains(packs, p => p.Id == "example-hearthfire-charm" && p.IsBuiltIn);

        foreach (var campaignId in new[] { CoreProtectedContent.DefaultProceduralCampaignId, CoreProtectedContent.TutorialCampaignId })
        {
            var campaign = packs.Single(p => p.Id == campaignId);
            var composed = ContentPackLoader.Compose(new[] { basePack, campaign, exampleMod }, validateDomainRules: true);
            Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
            Assert.NotNull(composed.Content);
            Assert.True(composed.Content!.Items.ContainsKey("hearthfire-charm"));
            Assert.Equal("Hearthfire Torch", composed.Content.LightSources["torch"].Name);
            Assert.Equal(25, composed.Content.LightSources["torch"].BrightRadiusFeet);
            Assert.Contains(composed.Warnings, w =>
                w.ContentType == "LightSources" &&
                w.RecordId == "torch" &&
                w.OverriddenPackId == CoreProtectedContent.DefaultBasePackId &&
                w.OverridingPackId == "example-hearthfire-charm");
        }
    }

    [Fact]
    public async Task CompiledOnlyContentRoot_DiscoversArchivesAndLoadsWithoutLooseJson()
    {
        var sourceRoot = ResolveContentRoot();
        var compiledOnlyRoot = Path.Combine(this.tempDir, "compiled-only");
        var archiveDir = Path.Combine(compiledOnlyRoot, "Compiled");
        Directory.CreateDirectory(archiveDir);
        var packs = new[]
        {
            (Id: CoreProtectedContent.DefaultBasePackId, Directory: Path.Combine(sourceRoot, "Base")),
            (Id: CoreProtectedContent.DefaultProceduralCampaignId, Directory: Path.Combine(sourceRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId)),
            (Id: CoreProtectedContent.TutorialCampaignId, Directory: Path.Combine(sourceRoot, "Campaigns", CoreProtectedContent.TutorialCampaignId)),
        };
        foreach (var pack in packs)
        {
            Assert.True(Directory.Exists(pack.Directory), pack.Directory);
            var compiledDir = Path.Combine(sourceRoot, "Compiled", pack.Id);
            ContentPackLoader.CreateArchiveFromDirectory(
                pack.Directory,
                Path.Combine(archiveDir, pack.Id + ContentPackLoader.ArchiveExtension),
                Directory.Exists(compiledDir) ? compiledDir : null);
        }

        // No Base/, Campaigns/, Mods/, or loose JSON exists under the compiled-only root.
        Assert.False(Directory.Exists(Path.Combine(compiledOnlyRoot, "Base")));
        var discovered = ContentPackLoader.DiscoverBuiltInPacks(compiledOnlyRoot);
        Assert.Equal(3, discovered.Count);
        Assert.All(discovered, pack => Assert.Equal(PackSourceKind.Archive, pack.SourceKind));
        Assert.Contains(discovered, pack => pack.Id == CoreProtectedContent.DefaultBasePackId && pack.Kind == PackKind.Base);
        Assert.Contains(discovered, pack => pack.Id == CoreProtectedContent.TutorialCampaignId && pack.Kind == PackKind.Campaign);

        var content = await new JsonContentLoader(compiledOnlyRoot).LoadAsync();
        Assert.Contains("watchtower-village", content.Scenes.Keys);
        Assert.Contains("longsword", content.Items.Keys);
        Assert.Contains("watchtower-tutorial", content.Quests.Keys);
    }

    [Fact]
    public async Task JsonContentLoader_WhenNoLooseOrCompiledContentExists_FailsWithActionableError()
    {
        var emptyRoot = Path.Combine(this.tempDir, "empty-content");
        Directory.CreateDirectory(emptyRoot);
        var exception = await Assert.ThrowsAsync<InvalidDataException>(
            () => new JsonContentLoader(emptyRoot).LoadAsync());
        Assert.Contains("No content packs found", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Compiled", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("pack.json", exception.Message, StringComparison.OrdinalIgnoreCase);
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

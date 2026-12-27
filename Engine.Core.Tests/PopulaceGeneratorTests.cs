// <copyright file="PopulaceGeneratorTests.cs" company="toddcarnes">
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
/// Pure deterministic tests for <see cref="PopulaceGenerator"/>: NPC identities, merchants,
/// template-driven dialogue tokens, content isolation, and starter archetype coverage.
/// </summary>
public sealed class PopulaceGeneratorTests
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

    private static (OverlandMap Map, WorldCivics WorldCivics) BuildWorld(ulong seed = 424242UL, WorldSize size = WorldSize.Small)
    {
        var content = ProceduralContent.Value;
        var map = OverlandGenerator.Generate(
            seed,
            content,
            "wilds-borderlands",
            new WorldGenerationOptions(Size: size, SettlementDensity: 0.85));
        var civics = CivicsGenerator.GenerateWorldCivics(seed, map, content);
        return (map, civics);
    }

    private static IEnumerable<OverlandSite> Settlements(OverlandMap map)
        => map.Sites.Values.Where(s => s.IsSettlement).OrderBy(s => s.SiteId, StringComparer.Ordinal);

    private static string Snapshot(object value) => Newtonsoft.Json.JsonConvert.SerializeObject(value);

    private static SettlementPopulace GenerateForSite(
        GameContent content,
        OverlandMap map,
        WorldCivics worldCivics,
        OverlandSite site,
        GeneratedSettlement? settlement = null)
    {
        var civics = CivicsGenerator.GenerateSettlementCivics(worldCivics, site, content, site.IsStartingSite);
        settlement ??= SettlementGenerator.GenerateForSite(map, site, content).Value;
        return PopulaceGenerator.GenerateSettlementPopulace(worldCivics.WorldSeed, map, site, settlement, content, worldCivics, civics);
    }

    [Fact]
    public void ProceduralContent_ContainsStarterPopulaceArchetypes()
    {
        var content = ProceduralContent.Value;

        Assert.Equal(17, content.NpcTemplates.Count);
        Assert.Contains("frontier-magistrate", content.NpcTemplates.Keys);
        Assert.Contains("frontier-guild-agent", content.NpcTemplates.Keys);
        Assert.Contains("frontier-fence", content.NpcTemplates.Keys);
        Assert.Contains(content.NpcTemplates.Values, t => t.Role == NpcTemplateRole.Noble);
        Assert.Contains(content.NpcTemplates.Values, t => t.Role == NpcTemplateRole.GuildAgent);
        Assert.Contains(content.NpcTemplates.Values, t => t.Role == NpcTemplateRole.Fence);
        Assert.Contains(content.NpcTemplates.Values, t => t.EligibleFactionCategories is { Count: > 0 });

        Assert.True(content.MerchantArchetypes.Count >= 16);
        Assert.Contains(content.MerchantArchetypes.Values, a => a.IsFallback);
        Assert.Contains("frontier-blacksmith", content.MerchantArchetypes.Keys);
        Assert.Contains("frontier-tavern", content.MerchantArchetypes.Keys);
        Assert.Contains("frontier-apothecary", content.MerchantArchetypes.Keys);
        Assert.Contains("frontier-quartermaster", content.MerchantArchetypes.Keys);
        Assert.Contains("frontier-fence", content.MerchantArchetypes.Keys);

        Assert.True(content.DialogueArchetypes.Count >= 18);
        Assert.Contains(content.DialogueArchetypes.Values, a => a.IsFallback);
        Assert.Contains(content.DialogueArchetypes.Values, a => a.RequiresQuestTemplate);
        Assert.Contains(content.DialogueArchetypes.Values, a => a.EligibleNpcRoles?.Contains(NpcTemplateRole.Innkeeper) == true);
        Assert.All(content.DialogueArchetypes.Values, a =>
        {
            Assert.NotNull(a.Nodes);
            Assert.Contains(a.Nodes, n => string.Equals(n.Id, a.EntryNodeId, StringComparison.OrdinalIgnoreCase));
        });

        var errors = ProceduralContentValidator.Validate(content);
        Assert.Empty(errors);
    }

    [Fact]
    public void AmbientNpcTemplates_HaveSchedulesDispositionsAndDeterministicPlacement()
    {
        var content = ProceduralContent.Value;
        var ambientIds = new[]
        {
            "frontier-farmer",
            "frontier-hunter",
            "frontier-traveler",
            "frontier-child",
        };
        foreach (var id in ambientIds)
        {
            Assert.True(content.NpcTemplates.TryGetValue(id, out var template), $"Missing ambient NPC template '{id}'.");
            Assert.NotEmpty(template!.Schedule ?? Array.Empty<NpcScheduleSlot>());
            Assert.NotEmpty(template.DispositionTags ?? Array.Empty<string>());
        }

        var (map, worldCivics) = BuildWorld();
        var placedAny = false;
        foreach (var site in Settlements(map))
        {
            var first = GenerateForSite(content, map, worldCivics, site);
            var second = GenerateForSite(content, map, worldCivics, site);
            Assert.Equal(Snapshot(first), Snapshot(second));
            Assert.All(
                first.Npcs.Where(npc => ambientIds.Contains(npc.TemplateId, StringComparer.OrdinalIgnoreCase)),
                npc => Assert.NotEmpty(npc.Schedule));
            placedAny |= first.Npcs.Any(npc => ambientIds.Contains(npc.TemplateId, StringComparer.OrdinalIgnoreCase));
        }

        Assert.True(placedAny, "Expected at least one generated settlement to place an ambient civilian template.");
    }

    [Fact]
    public void GenerateSettlementPopulace_IsDeterministicAndUsesGeneratedIds()
    {
        var content = ProceduralContent.Value;
        var (map, worldCivics) = BuildWorld();
        var sites = Settlements(map).Take(3).ToList();
        Assert.NotEmpty(sites);

        foreach (var site in sites)
        {
            var first = GenerateForSite(content, map, worldCivics, site);
            var second = GenerateForSite(content, map, worldCivics, site);
            Assert.Equal(Snapshot(first), Snapshot(second));

            var settlement = SettlementGenerator.GenerateForSite(map, site, content).Value;
            Assert.Equal(site.SiteId, first.SiteId);
            Assert.Equal($"scene-{site.SiteId}", first.SceneId);
            Assert.NotEmpty(first.Npcs);
            Assert.NotEmpty(first.Merchants);
            Assert.NotEmpty(first.Dialogues);

            Assert.Equal(first.Npcs.Count, first.Npcs.Select(n => n.NpcId).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(first.Npcs.Count, first.Npcs.Select(n => n.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(first.Merchants.Count, first.Merchants.Select(m => m.MerchantId).Distinct(StringComparer.OrdinalIgnoreCase).Count());

            var npcIds = first.Npcs.Select(n => n.NpcId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var anchorById = settlement.NpcAnchors.ToDictionary(a => a.AnchorId, StringComparer.OrdinalIgnoreCase);
            foreach (var npc in first.Npcs)
            {
                Assert.StartsWith($"civic-npc-{site.SiteId}-", npc.NpcId, StringComparison.Ordinal);
                Assert.Equal(first.SceneId, npc.SceneId);
                Assert.Equal(first.SceneId, npc.Definition.SceneId);
                Assert.Equal(npc.NpcId, npc.Definition.Id);
                Assert.Equal(npc.Name, npc.Definition.Name);
                Assert.True(npc.MaxHp >= 1);
                Assert.InRange(npc.Level, 1, 20);
                if (npc.MerchantId is null)
                {
                    Assert.True(anchorById.TryGetValue(npc.AnchorId, out var anchor));
                    Assert.Equal(anchor!.Position, npc.Position);
                    Assert.Equal(anchor.Position.X, npc.Definition.X);
                    Assert.Equal(anchor.Position.Y, npc.Definition.Y);
                    Assert.Equal(anchor.Position.Z, npc.Definition.Z);
                    Assert.Contains(anchor.ReferenceId, content.NpcTemplates.Keys);
                    Assert.Equal(anchor.ReferenceId, npc.TemplateId);
                }
                else
                {
                    Assert.True(first.TryGetMerchant(npc.MerchantId, out var merchant));
                    Assert.Same(npc.NpcId, merchant!.NpcId);
                    Assert.Equal(merchant.Position, npc.Position);
                }
            }

            foreach (var merchant in first.Merchants)
            {
                Assert.StartsWith($"civic-merchant-{site.SiteId}-", merchant.MerchantId, StringComparison.Ordinal);
                Assert.Contains(merchant.ArchetypeId, content.MerchantArchetypes.Keys);
                Assert.Contains(merchant.NpcId, npcIds);
                Assert.Equal(first.SceneId, merchant.SceneId);
                Assert.Equal(merchant.MerchantId, merchant.Definition.Id);
                Assert.Equal(merchant.NpcId, merchant.Definition.NpcId);
                Assert.Contains(merchant.AnchorId, settlement.MerchantAnchors.Select(a => a.AnchorId));
            }

            foreach (var dialogue in first.Dialogues)
            {
                Assert.Equal($"civic-dialogue-{dialogue.NpcId}", dialogue.DialogueId);
                Assert.Equal(dialogue.DialogueId, dialogue.Definition.Id);
                Assert.Equal(dialogue.NpcId, dialogue.Definition.NpcId);
                Assert.Contains(dialogue.NpcId, npcIds);
                Assert.Contains(dialogue.ArchetypeId, content.DialogueArchetypes.Keys);
                var boundNpc = first.Npcs.Single(n => string.Equals(n.NpcId, dialogue.NpcId, StringComparison.OrdinalIgnoreCase));
                Assert.Equal(dialogue.DialogueId, boundNpc.Definition.DefaultDialogueId);
                Assert.Contains(dialogue.DialogueId, boundNpc.DialogueIds);
                Assert.NotEmpty(dialogue.Definition.Nodes);
            }
        }
    }

    [Fact]
    public void GenerateSettlementPopulace_HasZeroHardcodedStoryNpcLeakageAcrossWorlds()
    {
        var content = ProceduralContent.Value;
        var authoredNames = content.WorldStates.Values
            .SelectMany(ws => ws.Npcs ?? Array.Empty<WorldNpcDefinition>())
            .SelectMany(n => new[] { n.Id, n.Name })
            .Concat(content.Dialogues.Values.SelectMany(d => new[] { d.Id, d.Name, d.NpcId }))
            .Concat(content.Merchants.Values.SelectMany(m => new[] { m.Id, m.Name }))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToArray();
        var watchtowerIds = new[] { "captain-bren", "scout-elara", "captain-bren-watchtower", "watchtower-world", "watch-guard" };
        var watchtowerNames = new[] { "Captain Bren", "Scout Elara", "Collapsed Watchtower" };

        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenMerchantArchetypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seeds = new[] { 101UL, 202UL, 303UL, 987654UL };
        foreach (var seed in seeds)
        {
            var (map, worldCivics) = BuildWorld(seed);
            var sites = Settlements(map).ToList();
            Assert.NotEmpty(sites);
            foreach (var site in sites)
            {
                var populace = GenerateForSite(content, map, worldCivics, site);
                var serialized = Snapshot(populace);
                foreach (var id in watchtowerIds)
                {
                    Assert.DoesNotContain(id, serialized, StringComparison.OrdinalIgnoreCase);
                }

                foreach (var name in watchtowerNames)
                {
                    Assert.DoesNotContain(name, serialized, StringComparison.OrdinalIgnoreCase);
                }

                Assert.DoesNotContain(populace.Npcs, n => authoredNames.Contains(n.NpcId, StringComparer.OrdinalIgnoreCase));
                Assert.DoesNotContain(populace.Merchants, m => authoredNames.Contains(m.MerchantId, StringComparer.OrdinalIgnoreCase));
                Assert.DoesNotContain(populace.Dialogues, d => authoredNames.Contains(d.DialogueId, StringComparer.OrdinalIgnoreCase));
                Assert.All(populace.Npcs, n => Assert.StartsWith("civic-npc-", n.NpcId, StringComparison.Ordinal));
                Assert.All(populace.Merchants, m => Assert.StartsWith("civic-merchant-", m.MerchantId, StringComparison.Ordinal));
                Assert.All(populace.Dialogues, d => Assert.StartsWith("civic-dialogue-", d.DialogueId, StringComparison.Ordinal));

                var staticFactionIds = new[] { "wilds-wardens", "free-merchants-league", "lantern-scholars", "iron-raiders" };
                Assert.All(populace.Npcs, n =>
                {
                    if (n.FactionId is not null)
                    {
                        Assert.DoesNotContain(n.FactionId, staticFactionIds);
                        Assert.Contains(n.FactionId, worldCivics.Factions.Select(f => f.Id));
                    }
                });
                var expectedController = CivicsGenerator.GenerateSettlementCivics(worldCivics, site, content, site.IsStartingSite).ControllingFactionId;
                Assert.All(populace.Merchants, m =>
                {
                    Assert.DoesNotContain(m.Definition.FactionId, staticFactionIds);
                    Assert.Equal(expectedController, m.Definition.FactionId);
                });

                foreach (var npc in populace.Npcs)
                {
                    seenNames.Add(npc.Name);
                }

                foreach (var merchant in populace.Merchants)
                {
                    seenMerchantArchetypes.Add(merchant.ArchetypeId);
                }
            }
        }

        Assert.True(seenNames.Count > 5);
        Assert.True(seenMerchantArchetypes.Count >= 2);
    }

    [Fact]
    public void GenerateSettlementPopulace_DialogueTokensResolveToGeneratedContent()
    {
        var content = ProceduralContent.Value;
        var (map, worldCivics) = BuildWorld(424242UL, WorldSize.Small);
        var sites = Settlements(map).ToList();
        Assert.NotEmpty(sites);

        var foundQuestDialogue = false;
        var foundTokenizedPaths = false;
        var runtimeTokenNames = new[] { "{npc.", "{settlement.", "{world.", "{region.", "{faction.", "{controller.", "{jurisdiction.", "{economy.", "{merchant.", "{quest.", "{site.", "{target." };
        foreach (var site in sites)
        {
            var civics = CivicsGenerator.GenerateSettlementCivics(worldCivics, site, content, site.IsStartingSite);
            var populace = GenerateForSite(content, map, worldCivics, site);
            foreach (var dialogue in populace.Dialogues)
            {
                var archetype = content.DialogueArchetypes[dialogue.ArchetypeId];
                var npc = populace.Npcs.Single(n => string.Equals(n.NpcId, dialogue.NpcId, StringComparison.OrdinalIgnoreCase));
                var serialized = Snapshot(dialogue.Definition);
                var isQuestDialogue = archetype.RequiresQuestTemplate ||
                                      archetype.EligibleQuestTemplateCategories is { Count: > 0 } ||
                                      archetype.EligibleQuestTemplateIds is { Count: > 0 };
                var talkTimeTokenNames = new[] { "{quest.", "{site.", "{target.", "{merchant.", "{region." };
                foreach (var badToken in runtimeTokenNames)
                {
                    if (isQuestDialogue && talkTimeTokenNames.Any(t => string.Equals(t, badToken, StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    Assert.DoesNotContain(badToken, serialized, StringComparison.OrdinalIgnoreCase);
                }

                Assert.Contains(dialogue.Definition.Nodes, n => string.Equals(n.Speaker, npc.Name, StringComparison.Ordinal));
                Assert.All(dialogue.Definition.Nodes, n =>
                {
                    Assert.DoesNotContain("{npc.name}", n.Text, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("{settlement.name}", n.Text, StringComparison.OrdinalIgnoreCase);
                    Assert.DoesNotContain("{faction.name}", n.Text, StringComparison.OrdinalIgnoreCase);
                    if (!isQuestDialogue)
                    {
                        Assert.DoesNotContain("{quest.title}", n.Text, StringComparison.OrdinalIgnoreCase);
                        Assert.DoesNotContain("{site.name}", n.Text, StringComparison.OrdinalIgnoreCase);
                    }
                });

                foreach (var node in dialogue.Definition.Nodes)
                {
                    foreach (var effect in node.OnEnterEffects ?? Array.Empty<EffectAction>())
                    {
                        if (effect.Key is not null)
                        {
                            Assert.DoesNotContain("{settlement.id}", effect.Key, StringComparison.OrdinalIgnoreCase);
                            Assert.DoesNotContain("{npc.id}", effect.Key, StringComparison.OrdinalIgnoreCase);
                            if (effect.Key.StartsWith("civic.", StringComparison.Ordinal))
                            {
                                Assert.Contains(site.SiteId, effect.Key, StringComparison.OrdinalIgnoreCase);
                                Assert.Contains(npc.NpcId, effect.Key, StringComparison.OrdinalIgnoreCase);
                                foundTokenizedPaths = true;
                            }
                        }
                    }

                    foreach (var choice in node.Choices ?? Array.Empty<DialogueChoiceDefinition>())
                    {
                        foreach (var effect in choice.Effects ?? Array.Empty<EffectAction>())
                        {
                            if (effect.TargetId is not null)
                            {
                                Assert.DoesNotContain("{", effect.TargetId, StringComparison.Ordinal);
                            }

                            if (string.Equals(effect.Kind.ToString(), "ModifyFactionReputation", StringComparison.Ordinal))
                            {
                                Assert.Equal(npc.FactionId ?? civics.ControllingFactionId, effect.TargetId);
                            }
                        }

                        if (choice.SkillCheck?.SuccessEffects is not null)
                        {
                            foreach (var effect in choice.SkillCheck.SuccessEffects)
                            {
                                if (effect.TargetId is not null)
                                {
                                    Assert.DoesNotContain("{", effect.TargetId, StringComparison.Ordinal);
                                    Assert.Equal(npc.NpcId, effect.TargetId);
                                }
                            }
                        }
                    }
                }

                if (archetype.RequiresQuestTemplate)
                {
                    foundQuestDialogue = true;
                    Assert.Contains(dialogue.Definition.Nodes, n => n.Text.Contains("quest", StringComparison.OrdinalIgnoreCase) || !n.Text.Contains("{", StringComparison.Ordinal));
                    Assert.All(dialogue.Definition.Nodes, n => Assert.NotEqual(string.Empty, n.Text.Trim()));
                }

                Assert.Contains("civic-dialogue-", dialogue.DialogueId, StringComparison.Ordinal);
            }
        }

        Assert.True(foundQuestDialogue);
        Assert.True(foundTokenizedPaths);
    }

    [Fact]
    public void GenerateSettlementPopulace_MerchantsBindEconomyPolicyAndScaleStock()
    {
        var content = ProceduralContent.Value;
        var (map, worldCivics) = BuildWorld(424242UL, WorldSize.Small);
        var sites = Settlements(map).ToList();
        Assert.NotEmpty(sites);

        var sawMerchant = false;
        foreach (var site in sites)
        {
            var civics = CivicsGenerator.GenerateSettlementCivics(worldCivics, site, content, site.IsStartingSite);
            var tier = Math.Clamp(site.SettlementTier > 0 ? site.SettlementTier : 1, 1, 3);
            var danger = Math.Clamp(site.DangerTier, 1, 4);
            var populace = GenerateForSite(content, map, worldCivics, site);
            foreach (var merchant in populace.Merchants)
            {
                sawMerchant = true;
                var def = merchant.Definition;
                var archetype = content.MerchantArchetypes[merchant.ArchetypeId];
                Assert.Equal($"civic-economy-{site.SiteId}", def.EconomyPolicyId);
                Assert.Equal($"civic-jurisdiction-{site.SiteId}", def.JurisdictionId);
                Assert.Equal(civics.ControllingFactionId, def.FactionId);
                Assert.NotEqual("wilds-wardens", def.FactionId);
                Assert.Equal(merchant.SceneId, def.SceneId);
                Assert.Equal(merchant.Position.X, def.X);
                Assert.Equal(merchant.Position.Y, def.Y);
                Assert.Equal(merchant.Position.Z, def.Z);
                Assert.Contains("procedural", def.Tags!);
                Assert.Contains($"archetype-{archetype.Id}", def.Tags!);
                Assert.Contains($"tier-{tier}", def.Tags!);
                Assert.Contains($"danger-{danger}", def.Tags!);

                Assert.NotNull(def.TradePolicy);
                Assert.InRange(def.TradePolicy!.BuyPriceMultiplier, civics.EconomyPolicy.Settings.MinPriceMultiplier, civics.EconomyPolicy.Settings.MaxPriceMultiplier);
                if (archetype.Haggling is not null)
                {
                    Assert.Equal(archetype.Haggling.AllowHaggling && civics.EconomyPolicy.Settings.HagglingEnabled, def.Haggling!.AllowHaggling);
                }

                Assert.NotNull(def.RestockSchedule);
                if (archetype.RestockSchedule is not null && archetype.RestockSchedule.Mode != RestockScheduleMode.Never)
                {
                    var expectedInterval = Math.Max(0, (int)Math.Round(archetype.RestockSchedule.IntervalHours * civics.EconomyPolicy.RestockIntervalHoursMultiplier, MidpointRounding.AwayFromZero));
                    Assert.Equal(expectedInterval, def.RestockSchedule!.IntervalHours);
                }

                Assert.NotNull(def.StockEntries);
                Assert.NotEmpty(def.StockEntries!);
                foreach (var entry in def.StockEntries!)
                {
                    Assert.Contains(entry.ItemId, content.Items.Keys);
                    Assert.True(entry.MinQuantity > 0);
                    Assert.Equal(entry.MinQuantity, entry.MaxQuantity);
                    if (entry.IsContraband)
                    {
                        Assert.False(civics.EconomyPolicy.Settings.EnforceContrabandConfiscation);
                    }
                }

                if (archetype.StockEntries is { Count: > 0 })
                {
                    var minQuantity = archetype.StockEntries.Min(e => e.MinQuantity);
                    if (minQuantity > 0)
                    {
                        var expectedMin = Math.Max(1, (int)Math.Round(minQuantity * (1.0 + (0.25 * (tier - 1)) + (0.15 * (danger - 1))), MidpointRounding.AwayFromZero));
                        Assert.True(def.StockEntries!.Sum(e => e.MinQuantity) >= expectedMin);
                    }
                }

                if (def.PriceModifiers is not null)
                {
                    foreach (var modifier in def.PriceModifiers)
                    {
                        foreach (var regionId in modifier.RegionIds ?? Array.Empty<string>())
                        {
                            Assert.DoesNotContain("{siteId}", regionId, StringComparison.OrdinalIgnoreCase);
                        }

                        foreach (var factionId in modifier.FactionIds ?? Array.Empty<string>())
                        {
                            Assert.DoesNotContain("{controller}", factionId, StringComparison.OrdinalIgnoreCase);
                            Assert.Equal(civics.ControllingFactionId, factionId);
                        }
                    }
                }

                foreach (var serviceId in def.ServiceIds ?? Array.Empty<string>())
                {
                    Assert.Contains(serviceId, content.Services.Keys);
                    var service = content.Services[serviceId];
                    if (service.Category == ServiceCategory.Spellcasting)
                    {
                        Assert.NotNull(service.Spellcasting);
                        var maxSpellLevel = civics.EconomyPolicy.SpellcastingServiceTable?.Max(t => t.SpellLevel) ?? -1;
                        Assert.True(service.Spellcasting!.SpellLevel <= maxSpellLevel);
                    }
                }

                if (civics.EconomyPolicy.Settings.EnforceContrabandConfiscation)
                {
                    Assert.False(def.TradePolicy.AcceptsContraband);
                }

                Assert.True(def.Wealth.StartingCopper > 0);
            }
        }

        Assert.True(sawMerchant);
    }

    [Fact]
    public void ProceduralContentValidator_ValidatesPopulaceArchetypeRulesAndTokens()
    {
        var content = ProceduralContent.Value;
        var badMerchant = new MerchantArchetypeDefinition(
            Id: "bad-merchant",
            Name: "Bad Merchant",
            Description: "Invalid merchant archetype.",
            MerchantType: MerchantType.GeneralStore,
            Wealth: new MerchantWealthDefinition(StartingCopper: 100),
            TradePolicy: new MerchantTradePolicyDefinition(),
            Weight: 0,
            MinDangerTier: 5,
            MaxDangerTier: 2,
            NpcTemplateIds: new[] { "missing-npc" },
            ServiceIds: new[] { "missing-service" },
            StockEntries: new[]
            {
                new MerchantStockPoolEntryDefinition(
                    EntryId: "bad-stock",
                    ItemId: "missing-item",
                    MinQuantity: 3,
                    MaxQuantity: 1,
                    MinSettlementTier: 4,
                    MaxSettlementTier: 1,
                    MinDangerTier: 9,
                    MaxDangerTier: 1),
            });
        var badDialogue = new DialogueArchetypeDefinition(
            Id: "bad-dialogue",
            Name: "Bad Dialogue",
            Description: "Invalid dialogue archetype.",
            EntryNodeId: "greeting",
            Nodes: new[]
            {
                new DialogueNodeDefinition(
                    Id: "greeting",
                    Speaker: "{npc.name}",
                    Text: "Hello {unknown.token}.",
                    Choices: new[]
                    {
                        new DialogueChoiceDefinition(Id: "leave", Text: "Bye.", EndsDialogue: true),
                    }),
            },
            Weight: 0);

        var modified = content with
        {
            MerchantArchetypes = new Dictionary<string, MerchantArchetypeDefinition>(content.MerchantArchetypes)
            {
                [badMerchant.Id] = badMerchant,
            },
            DialogueArchetypes = new Dictionary<string, DialogueArchetypeDefinition>(content.DialogueArchetypes)
            {
                [badDialogue.Id] = badDialogue,
            },
        };
        var errors = ProceduralContentValidator.Validate(modified);
        Assert.Contains(errors, e => e.Contains("MerchantArchetypes/bad-merchant: weight must be >= 1", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("MerchantArchetypes/bad-merchant: invalid danger tier range", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown NPC template 'missing-npc'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown service 'missing-service'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown item 'missing-item'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("invalid quantity range", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("invalid settlement tier range", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("DialogueArchetypes/bad-dialogue: weight must be >= 1", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown dialogue token '{unknown.token}'", StringComparison.Ordinal));

        var noFallback = content with
        {
            DialogueArchetypes = new Dictionary<string, DialogueArchetypeDefinition>
            {
                [badDialogue.Id] = badDialogue,
            },
            MerchantArchetypes = new Dictionary<string, MerchantArchetypeDefinition>
            {
                [badMerchant.Id] = badMerchant,
            },
        };
        var fallbackErrors = ProceduralContentValidator.Validate(noFallback);
        Assert.Contains(fallbackErrors, e => e.Contains("MerchantArchetypes: at least one archetype must be marked isFallback true", StringComparison.Ordinal));
        Assert.Contains(fallbackErrors, e => e.Contains("DialogueArchetypes: at least one archetype must be marked isFallback true", StringComparison.Ordinal));
    }

    [Fact]
    public void GenerateSettlementPopulace_ProducesDifferentWorldsForDifferentSeeds()
    {
        var content = ProceduralContent.Value;
        var snapshots = new HashSet<string>(StringComparer.Ordinal);
        foreach (var seed in new[] { 11UL, 22UL, 33UL, 44UL })
        {
            var (map, worldCivics) = BuildWorld(seed);
            var site = Settlements(map).First();
            var populace = GenerateForSite(content, map, worldCivics, site);
            snapshots.Add(Snapshot(populace));
        }

        Assert.Equal(4, snapshots.Count);
    }
}

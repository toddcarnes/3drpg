// <copyright file="DialogueQuestWorldContentTests.cs" company="toddcarnes">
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
/// Tests for Dialogue, Quest Graph, WorldState Catalog, and Localization structured content
/// loading and validation (#37).
/// </summary>
public sealed class DialogueQuestWorldContentTests
{
    private static readonly GameContent RealContent = new JsonContentLoader(FindContentRoot()).LoadAsync().GetAwaiter().GetResult();

    [Fact]
    public void RealContent_LoadsWorldStatesDialoguesQuestsAndLocalizations_AndPassesValidation()
    {
        Assert.Contains("watchtower-world", RealContent.WorldStates.Keys);
        Assert.Contains("captain-bren-watchtower", RealContent.Dialogues.Keys);
        Assert.Contains("clear-the-watchtower", RealContent.Quests.Keys);
        Assert.Contains("en-us-watchtower", RealContent.Localizations.Keys);

        var errors = DialogueQuestContentValidator.Validate(RealContent);
        Assert.Empty(errors);
        var watchtower = RealContent.Quests["clear-the-watchtower"];
        Assert.Equal("collapsed-watchtower", watchtower.Stages.Single(s => s.Id == "clear-goblins").LocationSceneId);
        Assert.Equal("watchtower-village", watchtower.Stages.Single(s => s.Id == "report-to-bren").LocationSceneId);
    }

    [Fact]
    public void Validator_RejectsUnknownStageLocationSceneId()
    {
        var original = RealContent.Quests["clear-the-watchtower"];
        var broken = original with
        {
            Stages = original.Stages
                .Select(stage => stage.Id == "clear-goblins" ? stage with { LocationSceneId = "missing-scene" } : stage)
                .ToArray(),
        };
        var content = RealContent with
        {
            Quests = new Dictionary<string, QuestDefinition>(RealContent.Quests)
            {
                [broken.Id] = broken,
            },
        };
        var errors = DialogueQuestContentValidator.Validate(content);
        Assert.Contains(errors, e => e.Contains("locationSceneId", StringComparison.OrdinalIgnoreCase) && e.Contains("missing-scene", StringComparison.Ordinal));
    }

    [Fact]
    public void ResolveMigratedKey_RemapsRenamedWorldStateKeys()
    {
        var resolved = DialogueQuestContentValidator.ResolveMigratedKey("watchtower.bren_met", RealContent.WorldStates.Values);
        Assert.Equal("watchtower.met_captain_bren", resolved);

        var unchanged = DialogueQuestContentValidator.ResolveMigratedKey("watchtower.goblin_patrol_cleared", RealContent.WorldStates.Values);
        Assert.Equal("watchtower.goblin_patrol_cleared", unchanged);
    }

    [Fact]
    public void Validator_RejectsUnreachableDialogueNode_AndDeadEndNode()
    {
        var brokenDialogue = new DialogueDefinition(
            Id: "broken-dialogue",
            Name: "Broken",
            Description: string.Empty,
            NpcId: "captain-bren",
            EntryNodeId: "start",
            Nodes: new[]
            {
                new DialogueNodeDefinition(
                    Id: "start",
                    Speaker: "Captain Bren",
                    Text: "Hello.",
                    EndsDialogue: false,
                    Choices: Array.Empty<DialogueChoiceDefinition>()),
                new DialogueNodeDefinition(
                    Id: "orphan",
                    Speaker: "Captain Bren",
                    Text: "Nobody can reach this.",
                    EndsDialogue: true),
            });

        var content = RealContent with
        {
            Dialogues = new Dictionary<string, DialogueDefinition>(RealContent.Dialogues)
            {
                [brokenDialogue.Id] = brokenDialogue,
            },
        };

        var errors = DialogueQuestContentValidator.Validate(content);
        Assert.Contains(errors, e => e.Contains("unintended dead end", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("orphan", StringComparison.Ordinal) && e.Contains("unreachable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validator_RejectsWrongTypedWorldStateOperation_AndUnknownTextToken()
    {
        var badDialogue = new DialogueDefinition(
            Id: "bad-ops-dialogue",
            Name: "Bad Ops",
            Description: string.Empty,
            NpcId: "captain-bren",
            EntryNodeId: "start",
            OnEnterEffects: new[]
            {
                // AddCounter targeting a boolean flag instead of a counter
                new EffectAction(EffectKind.AddCounter, Key: "watchtower.met_captain_bren", IntValue: 1),
            },
            Nodes: new[]
            {
                new DialogueNodeDefinition(
                    Id: "start",
                    Speaker: "Captain Bren",
                    Text: "Hello {speaker.secret_eval}!",
                    LocalizationKey: "missing.loc.key",
                    EndsDialogue: true),
            });

        var content = RealContent with
        {
            Dialogues = new Dictionary<string, DialogueDefinition>(RealContent.Dialogues)
            {
                [badDialogue.Id] = badDialogue,
            },
        };

        var errors = DialogueQuestContentValidator.Validate(content);
        Assert.Contains(errors, e => e.Contains("undeclared world counter", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("speaker.secret_eval", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("missing.loc.key", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsQuestCycleInNonRepeatableQuest_AndMissingRewardItem()
    {
        var cyclicQuest = new QuestDefinition(
            Id: "cyclic-quest",
            Name: "Cyclic",
            Description: "Loops forever.",
            EntryStageId: "s1",
            Repeatable: false,
            Stages: new[]
            {
                new QuestStageDefinition(
                    Id: "s1",
                    Name: "Stage 1",
                    Description: "Go to s2.",
                    Transitions: new[] { new QuestTransitionDefinition("s2") }),
                new QuestStageDefinition(
                    Id: "s2",
                    Name: "Stage 2",
                    Description: "Loop back to s1 or end.",
                    Transitions: new[]
                    {
                        new QuestTransitionDefinition("s1"),
                        new QuestTransitionDefinition("done"),
                    }),
                new QuestStageDefinition(
                    Id: "done",
                    Name: "Done",
                    Description: "Finished.",
                    IsTerminal: true,
                    Outcome: QuestOutcome.Completed,
                    Rewards: new QuestRewardDefinition(Xp: 50, ItemIds: new[] { "nonexistent-sword" })),
            });

        var content = RealContent with
        {
            Quests = new Dictionary<string, QuestDefinition>(RealContent.Quests)
            {
                [cyclicQuest.Id] = cyclicQuest,
            },
        };

        var errors = DialogueQuestContentValidator.Validate(content);
        Assert.Contains(errors, e => e.Contains("contains a cycle", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("nonexistent-sword", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsCircularWorldStateMigrationRemap()
    {
        var existing = RealContent.WorldStates["watchtower-world"];
        var badCatalog = existing with
        {
            Migrations = new[]
            {
                new WorldStateMigrationDefinition(
                    FromVersion: 1,
                    ToVersion: 2,
                    KeyRemaps: new Dictionary<string, string>
                    {
                        ["watchtower.met_captain_bren"] = "watchtower.ledger_recovered",
                        ["watchtower.ledger_recovered"] = "watchtower.met_captain_bren",
                    }),
            },
        };

        var content = RealContent with
        {
            WorldStates = new Dictionary<string, WorldStateCatalogDefinition>(RealContent.WorldStates)
            {
                [badCatalog.Id] = badCatalog,
            },
        };

        var errors = DialogueQuestContentValidator.Validate(content);
        Assert.Contains(errors, e => e.Contains("circular migration remap", StringComparison.OrdinalIgnoreCase));
    }

    private static string FindContentRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "Content")))
        {
            dir = dir.Parent;
        }

        return dir is not null
            ? Path.Combine(dir.FullName, "Content")
            : throw new DirectoryNotFoundException("Could not locate Content directory.");
    }
}

// <copyright file="CreationSpellSelectionTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Integration.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

/// <summary>Regression coverage for guided creation spell selection.</summary>
public sealed class CreationSpellSelectionTests : IDisposable
{
    private readonly string tempDirectory;

    public CreationSpellSelectionTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-creation-spells-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(this.tempDirectory))
            {
                Directory.Delete(this.tempDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void GetPreparedOptions_FiltersToSpellbookForSpellbookCasters()
    {
        var options = new[]
        {
            new CreationOptionMessage { Id = "magic-missile", Label = "Magic Missile" },
            new CreationOptionMessage { Id = "shield", Label = "Shield" },
            new CreationOptionMessage { Id = "burning-hands", Label = "Burning Hands" },
        };

        var filtered = CreationSpellSelection.GetPreparedOptions(options, new[] { "shield", "magic-missile", "sleep" });

        Assert.Equal(new[] { "magic-missile", "shield" }, filtered.Select(option => option.Id).ToArray());
        Assert.Same(options, CreationSpellSelection.GetPreparedOptions(options, spellbook: null));
    }

    [Fact]
    public void HasSpellcasting_RequiresSpellSaveDcPreview()
    {
        Assert.True(CreationSpellSelection.HasSpellcasting(new CreationPreviewMessage { SpellSaveDC = 13 }));
        Assert.False(CreationSpellSelection.HasSpellcasting(new CreationPreviewMessage()));
        Assert.False(CreationSpellSelection.HasSpellcasting(null));
    }

    [Fact]
    public async Task WizardCreation_PreparedOptionsComeFromSpellbookAndSubmissionAdvances()
    {
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"),
            rng: RngState.Create(4242));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "spellflow", Password = "secret" }));
        var controller = new CreationFlowController(profile.PlayerId, new ClientCreationTransport(client));
        Assert.True(await controller.StartAsync());
        Assert.Equal("Class", controller.CurrentStep!.StepName);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 1, Id = "wizard" }), controller.ErrorMessage);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 2, Ids = new[] { "arcana", "history" } }), controller.ErrorMessage);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 4, Id = "soldier" }), controller.ErrorMessage);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 3, Id = "human" }), controller.ErrorMessage);
        Assert.True(
            await controller.SubmitAsync(new CreationChoiceRequest
            {
                Kind = 5,
                AbilityScoreMethod = 0,
                AbilityScores = new Dictionary<string, int>
                {
                    ["Strength"] = 15,
                    ["Dexterity"] = 14,
                    ["Constitution"] = 13,
                    ["Intelligence"] = 12,
                    ["Wisdom"] = 10,
                    ["Charisma"] = 8,
                },
                BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
            }),
            controller.ErrorMessage);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }), controller.ErrorMessage);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }), controller.ErrorMessage);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }), controller.ErrorMessage);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }), controller.ErrorMessage);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }), controller.ErrorMessage);

        Assert.Equal("Spells", controller.CurrentStep!.StepName);
        Assert.True(await controller.NavigateBackAsync(), controller.ErrorMessage);
        Assert.Equal("Equipment", controller.CurrentStep!.StepName);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }), controller.ErrorMessage);
        Assert.Equal("FeaturesAndLanguages", controller.CurrentStep!.StepName);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10 }), controller.ErrorMessage);
        Assert.Equal("Spells", controller.CurrentStep!.StepName);

        var step = controller.CurrentStep!;
        var cantrips = step.Options.Where(option => option.Metadata?.GetValueOrDefault("level") == "0").ToArray();
        var levelOne = step.Options.Where(option => option.Metadata?.GetValueOrDefault("level") == "1").ToArray();
        var spellbookIds = new[] { "magic-missile", "shield", "mage-armor", "detect-magic", "find-familiar", "sleep" };
        var spellbook = levelOne.Where(option => spellbookIds.Contains(option.Id, StringComparer.Ordinal)).Select(option => option.Id).ToArray();
        Assert.Equal(6, spellbook.Length);

        var preparedOptions = CreationSpellSelection.GetPreparedOptions(levelOne, spellbook);
        Assert.All(preparedOptions, option => Assert.Contains(option.Id, spellbook));
        Assert.Contains(levelOne, option => option.Id == "burning-hands");
        Assert.DoesNotContain(preparedOptions, option => option.Id == "burning-hands");

        var prepared = new[] { "magic-missile", "shield", "mage-armor", "detect-magic" };
        Assert.All(prepared, spellId => Assert.Contains(preparedOptions, option => option.Id == spellId));
        Assert.True(
            await controller.SubmitAsync(new CreationChoiceRequest
            {
                Kind = 7,
                Cantrips = cantrips.Take(3).Select(option => option.Id).ToArray(),
                PreparedSpells = prepared,
                Spellbook = spellbook,
            }),
            controller.ErrorMessage);
        Assert.Equal("Details", controller.CurrentStep!.StepName);
    }

    private static string FindContentRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }
}

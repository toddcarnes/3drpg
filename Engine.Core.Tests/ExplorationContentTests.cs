namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Xunit;

public sealed class ExplorationContentTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task AllExplorationContentTypes_Load()
    {
        var content = await this.LoadAsync();

        Assert.Equal(4, content.LightSources.Count);
        Assert.Equal(7, content.Hazards.Count);
        Assert.Equal(2, content.Traps.Count);
        Assert.Equal(2, content.EncounterTables.Count);
        Assert.Equal(2, content.Scenes.Count);
        Assert.Contains("watchtower-village", content.Scenes.Keys);
        Assert.Contains("collapsed-watchtower", content.Scenes.Keys);
    }

    [Fact]
    public async Task LightSourcesAndHazards_HaveStructuredFields()
    {
        var content = await this.LoadAsync();

        var torch = content.LightSources["torch"];
        Assert.Equal(20, torch.BrightRadiusFeet);
        Assert.Equal(40, torch.DimRadiusFeet);
        Assert.True(torch.Consumable);
        Assert.Equal("torch", torch.ItemId);

        var dehydration = content.Hazards["dehydration"];
        Assert.Equal("dehydration", dehydration.Kind);
        Assert.Equal(15, dehydration.SaveDC);
        Assert.Equal(1, dehydration.ExhaustionLevels);

        var falling = content.Hazards["falling"];
        Assert.Equal("1d6", falling.DamageDice);
        Assert.Equal(DamageType.Bludgeoning, falling.DamageType);
    }

    [Fact]
    public async Task TrapsAndEncounterTables_HaveStructuredReferences()
    {
        var content = await this.LoadAsync();

        var trap = content.Traps["spike-trap"];
        Assert.Equal("enter-square", trap.Trigger);
        Assert.Equal(12, trap.PassivePerceptionDC);
        Assert.Equal(13, trap.DisarmDC);
        Assert.NotEmpty(trap.Effects);

        var table = content.EncounterTables["goblin-warrens"];
        Assert.Equal("hour", table.CheckFrequency);
        Assert.NotEmpty(table.Entries);
        Assert.All(table.Entries, entry => Assert.Contains(entry.MonsterId, content.Monsters.Keys));
        var patrol = content.EncounterTables["watchtower-patrol"];
        Assert.True(patrol.Entries.Count > 1);
        Assert.True(patrol.Entries.Select(entry => entry.MonsterId).Distinct().Count() > 1);
        Assert.Contains(patrol.Entries, entry => entry.MonsterId == "goblin-warrior");
    }

    [Fact]
    public async Task Scene_DefinesTerrainLightsDoorsTrapsAndEncounterBinding()
    {
        var content = await this.LoadAsync();
        var scene = content.Scenes["collapsed-watchtower"];

        Assert.Equal(11, scene.Width);
        Assert.Equal(8, scene.Height);
        Assert.Single(scene.Layers);
        var groundRows = scene.GetTerrainRows(0);
        Assert.Equal(8, groundRows.Count);
        Assert.All(groundRows, row => Assert.Equal(11, row.Length));
        Assert.Equal("wall", scene.TerrainLegend["#"]);
        Assert.Equal("floor", scene.TerrainLegend["."]);
        Assert.Contains(scene.Lights, l => l.LightSourceId == "torch" && l.IsLit);
        Assert.Contains(scene.Doors, d => d.Id == "entry-door" && d.Locked);
        Assert.Contains(scene.Doors, d => d.Id == "secret-passage" && d.Secret);
        Assert.Contains("spike-trap", scene.TrapIds);
        Assert.Contains("poison-needle-trap", scene.TrapIds);
        Assert.Equal("watchtower-patrol", scene.EncounterTableId);
        Assert.Contains(scene.Triggers, t => t.Event == "enter-scene");
        Assert.Contains(scene.Lights, l => content.LightSources.ContainsKey(l.LightSourceId));
        Assert.All(scene.TrapIds, id => Assert.Contains(id, content.Traps.Keys));
        Assert.Contains(scene.EncounterTableId, content.EncounterTables.Keys);
    }
}

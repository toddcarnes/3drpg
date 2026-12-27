namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Xunit;

public sealed class JsonContentLoaderTests
{
    private readonly TestContentFixture fixture = new();

    [Fact]
    public async Task LoadAsync_LoadsExpectedContentCounts()
    {
        IContentLoader loader = new JsonContentLoader(this.fixture.ContentRoot);

        var content = await loader.LoadAsync();

        Assert.Equal(12, content.Classes.Count);
        Assert.Equal(9, content.Species.Count);
        Assert.Equal(339, content.Spells.Count);
        Assert.Equal(619, content.Items.Count);
        Assert.Equal(330, content.Monsters.Count);
        Assert.Equal(4, content.Backgrounds.Count);
        Assert.Equal(17, content.Feats.Count);
        Assert.Equal(15, content.Conditions.Count);
    }

    [Fact]
    public async Task LoadAsync_SetsVersionAndTimestamp()
    {
        var loader = new JsonContentLoader(this.fixture.ContentRoot);

        var content = await loader.LoadAsync();

        Assert.Equal(1, content.Version.Major);
        Assert.Equal(0, content.Version.Minor);
        Assert.Equal(0, content.Version.Patch);
        Assert.Equal(64, content.Version.Hash.Length);
        Assert.True(content.LoadedAt > DateTime.MinValue);
    }

    [Fact]
    public async Task LoadAsync_DeserializesRepresentativeDefinitions()
    {
        var loader = new JsonContentLoader(this.fixture.ContentRoot);

        var content = await loader.LoadAsync();

        Assert.Equal("Fighter", content.Classes["fighter"].Name);
        Assert.Equal(10, content.Classes["fighter"].HitDie);
        Assert.Equal("Evocation", content.Spells["fireball"].School.ToString());
        Assert.Equal(3, content.Spells["fireball"].Level);
        Assert.Equal("Elf", content.Species["elf"].Name);
        Assert.Equal("Magic Initiate (Cleric)", content.Backgrounds["acolyte"].Feat);
        Assert.Equal("Longsword", content.Items["longsword"].Name);
        Assert.Equal("Goblin Warrior", content.Monsters["goblin-warrior"].Name);
        Assert.Equal("Alert", content.Feats["alert"].Name);
    }

    [Fact]
    public async Task ReloadAsync_RaisesContentReloadedEvent()
    {
        var loader = new JsonContentLoader(this.fixture.ContentRoot);
        GameContent? received = null;
        loader.ContentReloaded += content => received = content;

        await loader.ReloadAsync();

        Assert.NotNull(received);
        Assert.Equal(12, received!.Classes.Count);
    }

    [Fact]
    public async Task LoadAsync_MissingRoot_ThrowsDirectoryNotFound()
    {
        var loader = new JsonContentLoader(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => loader.LoadAsync());
    }
}

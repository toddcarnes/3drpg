namespace Engine.Core.Tests;

using System.Text.Json;
using Xunit;

public sealed class ContentFixtureTests
{
    private readonly TestContentFixture fixture = new();

    [Fact]
    public void ContentFixture_FindsRepositoryContentRoot()
    {
        Assert.True(Directory.Exists(this.fixture.ContentRoot));
        Assert.True(File.Exists(Path.Combine(this.fixture.ContentRoot, "Schemas", "class.schema.json")));
    }

    [Fact]
    public void Content_HasExpectedCoreCounts()
    {
        Assert.Equal(12, this.fixture.CountContentFiles("Classes"));
        Assert.Equal(9, this.fixture.CountContentFiles("Species"));
        Assert.Equal(4, this.fixture.CountContentFiles("Backgrounds"));
        Assert.Equal(339, this.fixture.CountContentFiles("Spells"));
        Assert.Equal(609, this.fixture.CountContentFiles("Items"));
        Assert.Equal(330, this.fixture.CountContentFiles("Monsters"));
        Assert.Equal(17, this.fixture.CountContentFiles("Feats"));
    }

    [Fact]
    public void Classes_DefineLevelFeatures_OneThroughTwenty()
    {
        var documents = this.fixture.LoadContentElements("Classes");

        foreach (var doc in documents)
        {
            var levels = doc.GetProperty("levelFeatures").EnumerateObject()
                .Select(p => int.Parse(p.Name))
                .OrderBy(n => n)
                .ToArray();
            Assert.Equal(Enumerable.Range(1, 20).ToArray(), levels);
        }
    }

    [Fact]
    public void Species_HaveExpectedLineageEntries()
    {
        var documents = this.fixture.LoadContentElements("Species");
        var lineageCount = 0;

        foreach (var doc in documents)
        {
            if (doc.TryGetProperty("lineages", out var lineages) && lineages.ValueKind == JsonValueKind.Array)
            {
                lineageCount += lineages.GetArrayLength();
            }
        }

        Assert.Equal(24, lineageCount);
    }

    [Fact]
    public void Backgrounds_HaveStartingEquipmentAndOriginFeat()
    {
        var documents = this.fixture.LoadContentElements("Backgrounds");

        foreach (var doc in documents)
        {
            Assert.False(string.IsNullOrWhiteSpace(doc.GetProperty("feat").GetString()));
            Assert.True(doc.GetProperty("startingEquipment").GetArrayLength() > 0);
        }
    }

    [Fact]
    public void ClassesAndBackgrounds_StartingEquipmentReferencesExist()
    {
        var itemIds = Directory.GetFiles(Path.Combine(this.fixture.ContentRoot, "Base", "Items"), "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var contentType in new[] { "Classes", "Backgrounds" })
        {
            var documents = this.fixture.LoadContentElements(contentType);
            foreach (var doc in documents)
            {
                foreach (var option in doc.GetProperty("startingEquipment").EnumerateArray())
                {
                    foreach (var item in option.GetProperty("items").EnumerateArray())
                    {
                        var itemId = item.GetProperty("itemId").GetString();
                        Assert.Contains(itemId, itemIds);
                    }
                }
            }
        }
    }

    [Fact]
    public void Spells_HaveClassListsAndValidLevels()
    {
        var documents = this.fixture.LoadContentElements("Spells");

        foreach (var doc in documents)
        {
            Assert.InRange(doc.GetProperty("level").GetInt32(), 0, 9);
            Assert.True(doc.GetProperty("classes").GetArrayLength() > 0);
        }
    }

    [Fact]
    public void Schemas_ArePresentForAllContentTypes()
    {
        var schemasDir = Path.Combine(this.fixture.ContentRoot, "Schemas");
        foreach (var file in new[]
        {
            "class.schema.json",
            "species.schema.json",
            "spell.schema.json",
            "item.schema.json",
            "monster.schema.json",
            "background.schema.json",
            "feat.schema.json",
        })
        {
            Assert.True(File.Exists(Path.Combine(schemasDir, file)), $"Missing schema {file}");
        }
    }
}

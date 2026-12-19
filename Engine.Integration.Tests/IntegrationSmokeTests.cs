namespace Engine.Integration.Tests;

using Xunit;

public sealed class IntegrationSmokeTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    private static string ContentRoot => Path.Combine(RepositoryRoot, "Content");

    [Fact]
    public void ContentRoot_ContainsAllExpectedContentDirectories()
    {
        foreach (var directory in new[] { "Classes", "Species", "Spells", "Items", "Monsters", "Backgrounds", "Feats", "Schemas" })
        {
            Assert.True(Directory.Exists(Path.Combine(ContentRoot, directory)), $"Missing content directory {directory}");
        }
    }

    [Fact]
    public void ContentSchemas_ArePresent()
    {
        var schemas = Path.Combine(ContentRoot, "Schemas");
        foreach (var schema in new[]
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
            Assert.True(File.Exists(Path.Combine(schemas, schema)), $"Missing schema {schema}");
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root containing RPGEngine.slnx.");
    }
}

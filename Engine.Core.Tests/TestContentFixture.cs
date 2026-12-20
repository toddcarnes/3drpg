namespace Engine.Core.Tests;

using System.Text.Json;

/// <summary>
/// Locates the repository content root for content-driven fixtures and tests.
/// </summary>
public sealed class TestContentFixture
{
    /// <summary>Repository root directory.</summary>
    public string RepositoryRoot { get; }

    /// <summary>Content directory root.</summary>
    public string ContentRoot => Path.Combine(this.RepositoryRoot, "Content");

    /// <summary>Initializes a fixture by walking up from the test output directory.</summary>
    public TestContentFixture()
    {
        this.RepositoryRoot = FindRepositoryRoot();
    }

    /// <summary>Counts JSON files in a content type directory (searching Base and default campaign when multi-pack).</summary>
    public int CountContentFiles(string contentType)
    {
        var dir = this.ResolveContentTypeDirectory(contentType);
        return dir is not null ? Directory.GetFiles(dir, "*.json").Length : 0;
    }

    /// <summary>Reads all JSON root elements in a content type directory.</summary>
    public List<JsonElement> LoadContentElements(string contentType)
    {
        var dir = this.ResolveContentTypeDirectory(contentType)
            ?? throw new DirectoryNotFoundException($"Could not locate content type directory '{contentType}' under '{this.ContentRoot}'.");
        return Directory.GetFiles(dir, "*.json")
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(f =>
            {
                using var document = JsonDocument.Parse(File.ReadAllText(f));
                return document.RootElement.Clone();
            })
            .ToList();
    }

    private string? ResolveContentTypeDirectory(string contentType)
    {
        var direct = Path.Combine(this.ContentRoot, contentType);
        if (Directory.Exists(direct))
        {
            return direct;
        }

        var inBase = Path.Combine(this.ContentRoot, "Base", contentType);
        if (Directory.Exists(inBase))
        {
            return inBase;
        }

        var inStarter = Path.Combine(this.ContentRoot, "Campaigns", "watchtower-frontier", contentType);
        if (Directory.Exists(inStarter))
        {
            return inStarter;
        }

        return null;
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

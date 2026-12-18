namespace Engine.Core.Abstractions;

/// <summary>
/// Abstraction for loading game content (classes, races, spells, items, etc.)
/// Implementations: JsonContentLoader (dev), MessagePackContentLoader (release)
/// </summary>
public interface IContentLoader
{
    /// <summary>
    /// Load all content from the content directory
    /// </summary>
    Task<GameContent> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reload content (for hot-reload in dev mode)
    /// </summary>
    Task ReloadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Event fired when content is reloaded
    /// </summary>
    event Action<GameContent>? ContentReloaded;
}

/// <summary>
/// Complete game content loaded from data files
/// </summary>
public sealed record GameContent
{
    public required IReadOnlyDictionary<string, ClassDefinition> Classes { get; init; }
    public required IReadOnlyDictionary<string, RaceDefinition> Races { get; init; }
    public required IReadOnlyDictionary<string, SpellDefinition> Spells { get; init; }
    public required IReadOnlyDictionary<string, ItemDefinition> Items { get; init; }
    public required IReadOnlyDictionary<string, MonsterDefinition> Monsters { get; init; }
    public required IReadOnlyDictionary<string, BackgroundDefinition> Backgrounds { get; init; }
    public required IReadOnlyDictionary<string, FeatDefinition> Feats { get; init; }
    public required ContentVersion Version { get; init; }
    public required DateTime LoadedAt { get; init; }
}

/// <summary>
/// Content version for compatibility checking
/// </summary>
public sealed record ContentVersion(int Major, int Minor, int Patch, string Hash)
{
    public override string ToString() => $"{Major}.{Minor}.{Patch}-{Hash[..8]}";
    
    public bool IsCompatibleWith(ContentVersion other) => Major == other.Major;
}
// <copyright file="ServerStoragePaths.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using Newtonsoft.Json;

/// <summary>Persisted user storage directory overrides stored in settings.json.</summary>
public sealed class StoragePathSettings
{
    /// <summary>Gets or sets optional custom data root directory.</summary>
    public string? DataDirectory { get; set; }

    /// <summary>Gets or sets optional custom saves directory.</summary>
    public string? SavesDirectory { get; set; }

    /// <summary>Gets or sets optional custom user packs directory.</summary>
    public string? PacksDirectory { get; set; }
}

/// <summary>
/// Resolves OS-standard user data, saves, profiles, and user packs directories with persistent
/// user overrides (settings.json) and CLI flag precedence (--data-dir, --saves, --packs, --profiles).
/// </summary>
public sealed class ServerStoragePaths
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ServerStoragePaths"/> class.
    /// </summary>
    /// <param name="dataDirectory">Resolved data root directory.</param>
    /// <param name="savesDirectory">Resolved saves directory.</param>
    /// <param name="packsDirectory">Resolved user packs root directory.</param>
    /// <param name="profileDatabasePath">Resolved profiles.db path.</param>
    /// <param name="settingsFilePath">Path to settings.json.</param>
    public ServerStoragePaths(
        string dataDirectory,
        string savesDirectory,
        string packsDirectory,
        string profileDatabasePath,
        string settingsFilePath)
    {
        this.DataDirectory = dataDirectory;
        this.SavesDirectory = savesDirectory;
        this.PacksDirectory = packsDirectory;
        this.ProfileDatabasePath = profileDatabasePath;
        this.SettingsFilePath = settingsFilePath;
    }

    /// <summary>Gets resolved data root directory.</summary>
    public string DataDirectory { get; }

    /// <summary>Gets resolved saves directory.</summary>
    public string SavesDirectory { get; }

    /// <summary>Gets resolved user packs directory.</summary>
    public string PacksDirectory { get; }

    /// <summary>Gets resolved user campaigns directory.</summary>
    public string UserCampaignsDirectory => Path.Combine(this.PacksDirectory, "campaigns");

    /// <summary>Gets resolved user mods directory.</summary>
    public string UserModsDirectory => Path.Combine(this.PacksDirectory, "mods");

    /// <summary>Gets resolved procedural world exports directory.</summary>
    public string ExportsDirectory => Path.Combine(this.DataDirectory, "exports");

    /// <summary>Gets resolved profiles SQLite database path.</summary>
    public string ProfileDatabasePath { get; }

    /// <summary>Gets path to persistent settings.json.</summary>
    public string SettingsFilePath { get; }

    /// <summary>Computes the OS-standard default user data directory for 3drpg.</summary>
    /// <returns>Absolute path to OS-standard user data directory.</returns>
    public static string GetDefaultDataDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData))
            {
                return Path.Combine(localAppData, "3drpg");
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
            {
                return Path.Combine(home, "Library", "Application Support", "3drpg");
            }
        }
        else
        {
            var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (!string.IsNullOrWhiteSpace(xdg))
            {
                return Path.Combine(xdg, "3drpg");
            }

            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
            {
                return Path.Combine(home, ".local", "share", "3drpg");
            }
        }

        return Path.GetFullPath("data");
    }

    /// <summary>Loads persisted storage settings from settings.json if present.</summary>
    /// <param name="settingsFilePath">Optional settings file path; defaults to OS data dir settings.json.</param>
    /// <returns>Loaded settings or empty defaults.</returns>
    public static StoragePathSettings LoadSettings(string? settingsFilePath = null)
    {
        var path = settingsFilePath ?? Path.Combine(GetDefaultDataDirectory(), "settings.json");
        if (!File.Exists(path))
        {
            return new StoragePathSettings();
        }

        try
        {
            var json = File.ReadAllText(path);
            return JsonConvert.DeserializeObject<StoragePathSettings>(json) ?? new StoragePathSettings();
        }
        catch (Exception)
        {
            return new StoragePathSettings();
        }
    }

    /// <summary>Saves user directory overrides to settings.json.</summary>
    /// <param name="settings">Settings to persist.</param>
    /// <param name="settingsFilePath">Optional settings file path; defaults to OS data dir settings.json.</param>
    public static void SaveSettings(StoragePathSettings settings, string? settingsFilePath = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var path = settingsFilePath ?? Path.Combine(GetDefaultDataDirectory(), "settings.json");
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
        File.WriteAllText(path, json);
    }

    /// <summary>Resolves effective storage paths from OS defaults, persisted settings.json, and CLI overrides.</summary>
    /// <param name="cliDataDir">Optional --data-dir override.</param>
    /// <param name="cliSavesDir">Optional --saves override.</param>
    /// <param name="cliPacksDir">Optional --packs override.</param>
    /// <param name="cliProfileDbPath">Optional --profiles override.</param>
    /// <param name="settingsFilePath">Optional settings.json path (for tests).</param>
    /// <returns>Resolved storage paths.</returns>
    public static ServerStoragePaths Resolve(
        string? cliDataDir = null,
        string? cliSavesDir = null,
        string? cliPacksDir = null,
        string? cliProfileDbPath = null,
        string? settingsFilePath = null)
    {
        var defaultData = GetDefaultDataDirectory();
        var effectiveSettingsFile = settingsFilePath ?? Path.Combine(defaultData, "settings.json");
        var persisted = LoadSettings(effectiveSettingsFile);

        var dataDir = !string.IsNullOrWhiteSpace(cliDataDir)
            ? Path.GetFullPath(cliDataDir)
            : !string.IsNullOrWhiteSpace(persisted.DataDirectory)
                ? Path.GetFullPath(persisted.DataDirectory)
                : defaultData;

        var savesDir = !string.IsNullOrWhiteSpace(cliSavesDir)
            ? Path.GetFullPath(cliSavesDir)
            : !string.IsNullOrWhiteSpace(persisted.SavesDirectory)
                ? Path.GetFullPath(persisted.SavesDirectory)
                : Path.Combine(dataDir, "saves");

        var packsDir = !string.IsNullOrWhiteSpace(cliPacksDir)
            ? Path.GetFullPath(cliPacksDir)
            : !string.IsNullOrWhiteSpace(persisted.PacksDirectory)
                ? Path.GetFullPath(persisted.PacksDirectory)
                : Path.Combine(dataDir, "packs");

        var profileDb = !string.IsNullOrWhiteSpace(cliProfileDbPath)
            ? Path.GetFullPath(cliProfileDbPath)
            : Path.Combine(dataDir, "profiles.db");

        return new ServerStoragePaths(dataDir, savesDir, packsDir, profileDb, effectiveSettingsFile);
    }

    /// <summary>Ensures data, saves, and user pack directories exist on disk.</summary>
    public void EnsureDirectoriesExist()
    {
        Directory.CreateDirectory(this.DataDirectory);
        Directory.CreateDirectory(this.SavesDirectory);
        Directory.CreateDirectory(this.PacksDirectory);
        Directory.CreateDirectory(this.UserCampaignsDirectory);
        Directory.CreateDirectory(this.UserModsDirectory);
        Directory.CreateDirectory(this.ExportsDirectory);
    }
}

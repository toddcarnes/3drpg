// <copyright file="ClientSettings.cs" company="toddcarnes">
// Copyright c 2026
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Persisted client-local TUI preferences. Storage directories, display/accessibility toggles,
/// map renderer selection, keybinding overrides, per-character hotbars, and onboarding flags live in one versioned document.
/// </summary>
internal sealed class ClientSettings
{
    /// <summary>Current settings document schema version.</summary>
    public const int CurrentVersion = 2;

    /// <summary>Gets or sets the settings document schema version.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>Gets or sets the custom content data directory override.</summary>
    public string? DataDirectory { get; set; }

    /// <summary>Gets or sets the custom saves directory override.</summary>
    public string? SavesDirectory { get; set; }

    /// <summary>Gets or sets the custom packs directory override.</summary>
    public string? PacksDirectory { get; set; }

    /// <summary>Gets or sets the persisted map renderer selection.</summary>
    public MapRenderMode MapRenderMode { get; set; } = MapRenderMode.DawnLikeNative16;

    /// <summary>Gets or sets a value indicating whether high-contrast display mode is enabled.</summary>
    public bool HighContrast { get; set; }

    /// <summary>Gets or sets a value indicating whether colorblind-safe labels and palette accents are enabled.</summary>
    public bool ColorBlindSafe { get; set; }

    /// <summary>Gets or sets a value indicating whether compact layout spacing is enabled.</summary>
    public bool CompactLayout { get; set; }

    /// <summary>Gets or sets keybinding overrides keyed by key action id.</summary>
    public Dictionary<string, string> KeyBindings { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets per-character hotbar slots keyed by canonical character id.</summary>
    public Dictionary<string, HotbarSlotAssignment?[]> Hotbars { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets or sets a value indicating whether the first-run welcome panel has been shown.</summary>
    public bool WelcomeSeen { get; set; }

    /// <summary>Gets or sets a value indicating whether the one-time character creation hint has been shown.</summary>
    public bool SoloCreationHintSeen { get; set; }

    /// <summary>Gets or sets a value indicating whether the one-time first-gameplay hint has been shown.</summary>
    public bool GameplayHintSeen { get; set; }

    /// <summary>Gets or sets a value indicating whether the one-time tutorial campaign briefing has been shown.</summary>
    public bool TutorialBriefingSeen { get; set; }

    /// <summary>Gets the current display/accessibility toggle state.</summary>
    public TuiDisplayOptions DisplayOptions => new(this.HighContrast, this.ColorBlindSafe, this.CompactLayout);

    /// <summary>Returns a clean copy with out-of-range values replaced by safe defaults.</summary>
    /// <returns>Normalized settings.</returns>
    public ClientSettings Normalized()
    {
        var bindings = this.KeyBindings is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(this.KeyBindings, StringComparer.Ordinal);
        return new ClientSettings
        {
            Version = CurrentVersion,
            DataDirectory = string.IsNullOrWhiteSpace(this.DataDirectory) ? null : this.DataDirectory,
            SavesDirectory = string.IsNullOrWhiteSpace(this.SavesDirectory) ? null : this.SavesDirectory,
            PacksDirectory = string.IsNullOrWhiteSpace(this.PacksDirectory) ? null : this.PacksDirectory,
            MapRenderMode = Enum.IsDefined(this.MapRenderMode) ? this.MapRenderMode : MapRenderMode.DawnLikeNative16,
            HighContrast = this.HighContrast,
            ColorBlindSafe = this.ColorBlindSafe,
            CompactLayout = this.CompactLayout,
            KeyBindings = bindings,
            Hotbars = HotbarRules.NormalizeHotbars(this.Hotbars),
            WelcomeSeen = this.WelcomeSeen,
            SoloCreationHintSeen = this.SoloCreationHintSeen,
            GameplayHintSeen = this.GameplayHintSeen,
            TutorialBriefingSeen = this.TutorialBriefingSeen,
        };
    }
}

/// <summary>
/// Loads and atomically saves <see cref="ClientSettings"/> at the OS client settings path.
/// Missing or corrupt files fall back to safe defaults.
/// </summary>
internal sealed class ClientSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientSettingsStore"/> class.
    /// </summary>
    /// <param name="path">Settings file path; defaults to the OS app-data settings path.</param>
    public ClientSettingsStore(string? path = null)
    {
        this.Path = string.IsNullOrWhiteSpace(path) ? GetDefaultPath() : path;
    }

    /// <summary>Gets the settings file path.</summary>
    public string Path { get; }

    /// <summary>Gets the default OS app-data settings file path.</summary>
    /// <returns>Settings file path.</returns>
    public static string GetDefaultPath()
    {
        var baseDir = OperatingSystem.IsWindows()
            ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "3drpg")
            : OperatingSystem.IsMacOS()
                ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "3drpg")
                : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "3drpg");
        return System.IO.Path.Combine(baseDir, "settings.json");
    }

    /// <summary>Loads settings from disk, falling back to defaults when missing or corrupt.</summary>
    /// <returns>Normalized settings.</returns>
    public ClientSettings Load()
    {
        if (!File.Exists(this.Path))
        {
            return new ClientSettings();
        }

        try
        {
            var json = File.ReadAllText(this.Path);
            var loaded = JsonSerializer.Deserialize<ClientSettings>(json, JsonOptions);
            return (loaded ?? new ClientSettings()).Normalized();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return new ClientSettings();
        }
    }

    /// <summary>Saves settings atomically by writing a temporary file and replacing the destination.</summary>
    /// <param name="settings">Settings to persist.</param>
    /// <param name="error">Error message when saving fails.</param>
    /// <returns>True when the file was written.</returns>
    public bool TrySave(ClientSettings settings, out string? error)
    {
        ArgumentNullException.ThrowIfNull(settings);
        error = null;
        var directory = System.IO.Path.GetDirectoryName(this.Path);
        var tempPath = this.Path + ".tmp";
        try
        {
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(settings.Normalized(), JsonOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, this.Path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = ex.Message;
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return false;
        }
    }
}

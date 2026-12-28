using System.IO;
using System.Text.Json;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// Loads and saves LiveWallpaperSettings as JSON at
/// %AppData%\Zooyie\live-wallpaper.json.
/// Best effort everywhere: a corrupt or unwritable settings file must never
/// crash the app, it just falls back to defaults.
/// </summary>
public static class LiveWallpaperSettingsStore
{
    public static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Zooyie", "live-wallpaper.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static LiveWallpaperSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var settings = JsonSerializer.Deserialize<LiveWallpaperSettings>(
                    File.ReadAllText(SettingsPath), JsonOptions);
                if (settings != null)
                {
                    return settings;
                }
            }
        }
        catch
        {
            // Corrupt settings file: fall through to defaults.
        }

        return new LiveWallpaperSettings();
    }

    public static void Save(LiveWallpaperSettings settings)
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, JsonOptions));
        }
        catch
        {
            // Settings are best-effort; a failed save must not crash the app.
        }
    }
}

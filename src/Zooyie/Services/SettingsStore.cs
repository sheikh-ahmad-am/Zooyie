using System.IO;
using System.Text.Json;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// Loads and saves ZooyieSettings as JSON at %AppData%\Zooyie\settings.json.
/// Best effort everywhere: a corrupt or unwritable settings file must never
/// crash the app, it just falls back to defaults.
/// </summary>
public static class SettingsStore
{
    public static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Zooyie", "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static ZooyieSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var settings = JsonSerializer.Deserialize<ZooyieSettings>(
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

        return new ZooyieSettings();
    }

    public static void Save(ZooyieSettings settings)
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

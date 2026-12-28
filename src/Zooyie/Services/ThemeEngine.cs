using System.IO;
using System.Text.Json;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// Zooyie's theme engine: the four built-in presets plus applying them.
///
/// The preset NAMES come from the user's own setup (the theme names he
/// already uses). The presets themselves are Zooyie's own work, built with
/// public Windows APIs only. Applying a theme means:
///   accent colour  -> WindowsLook.SetAccentColor (registry)
///   taskbar look   -> TaskbarGlass.ApplyEffect (SetWindowCompositionAttribute)
///   wallpaper      -> WindowsLook.SetWallpaper (only if the preset sets one)
/// </summary>
public class ThemeEngine
{
    private readonly ZooyieSettings _settings;

    public ThemeEngine(ZooyieSettings settings)
    {
        _settings = settings;
    }

    /// <summary>The themes from the user's own setup, as Zooyie presets.</summary>
    public static IReadOnlyList<ThemeProfile> BuiltInThemes { get; } = new[]
    {
        new ThemeProfile
        {
            Name = "SimplyTransparent",
            Description = "Fully see-through taskbar, lilac accent.",
            AccentColorHex = "#C4B5FD",
            TaskbarEffect = TaskbarEffect.Transparent,
            TransparencyLevel = 100
        },
        new ThemeProfile
        {
            Name = "TranslucentStartMenu",
            Description = "Acrylic taskbar with a soft lilac accent.",
            AccentColorHex = "#B79CFA",
            TaskbarEffect = TaskbarEffect.Acrylic,
            TransparencyLevel = 60
        },
        new ThemeProfile
        {
            Name = "TranslucentShell",
            Description = "Acrylic blur everywhere, deeper lilac.",
            AccentColorHex = "#A78BFA",
            TaskbarEffect = TaskbarEffect.Acrylic,
            TransparencyLevel = 40
        },
        new ThemeProfile
        {
            Name = "Translucent Explorer11",
            Description = "Light acrylic look. This one was OFF in your current setup.",
            AccentColorHex = "#C4B5FD",
            TaskbarEffect = TaskbarEffect.Acrylic,
            TransparencyLevel = 70,
            WasEnabledInUserSetup = false
        },
        new ThemeProfile
        {
            Name = "Midnight Lilac",
            Description = "Dark acrylic, barely there — the quiet one.",
            AccentColorHex = "#C4B5FD",
            TaskbarEffect = TaskbarEffect.Acrylic,
            TransparencyLevel = 50
        },
        new ThemeProfile
        {
            Name = "Soft Frost",
            Description = "Light blur, almost frosted glass.",
            AccentColorHex = "#B79CFA",
            TaskbarEffect = TaskbarEffect.Blur,
            TransparencyLevel = 80
        }
    };

    public ThemeProfile CurrentTheme =>
        AllThemes.FirstOrDefault(t => t.Name == _settings.SelectedThemeName)
        ?? BuiltInThemes[0];

    /// <summary>Folder for imported/shared theme files: %AppData%\Zooyie\themes.</summary>
    public static string CustomThemesFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zooyie", "themes");

    /// <summary>Built-in presets plus any imported theme files.</summary>
    public IReadOnlyList<ThemeProfile> AllThemes
    {
        get
        {
            var list = new List<ThemeProfile>(BuiltInThemes);
            list.AddRange(LoadCustomThemes());
            return list;
        }
    }

    /// <summary>Reads imported theme JSON files. A bad file is skipped, never fatal.</summary>
    public static List<ThemeProfile> LoadCustomThemes()
    {
        var result = new List<ThemeProfile>();
        try
        {
            var dir = CustomThemesFolder;
            if (!Directory.Exists(dir))
            {
                return result;
            }

            foreach (var file in Directory.GetFiles(dir, "*.json"))
            {
                try
                {
                    var theme = JsonSerializer.Deserialize<ThemeProfile>(File.ReadAllText(file));
                    if (theme != null && !string.IsNullOrWhiteSpace(theme.Name))
                    {
                        result.Add(theme);
                    }
                }
                catch
                {
                    // One bad file must not kill the list.
                }
            }
        }
        catch
        {
            // Best effort.
        }

        return result;
    }

    /// <summary>Saves a theme as a shareable JSON file in the themes folder.</summary>
    public static string? SaveCustomTheme(ThemeProfile theme)
    {
        try
        {
            Directory.CreateDirectory(CustomThemesFolder);
            var safe = string.Concat(theme.Name.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_'));
            if (string.IsNullOrWhiteSpace(safe))
            {
                safe = "theme";
            }

            var path = Path.Combine(CustomThemesFolder, safe + ".zooyie-theme.json");
            File.WriteAllText(path, JsonSerializer.Serialize(theme, new JsonSerializerOptions { WriteIndented = true }));
            return path;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Imports a theme JSON file into the themes folder. Returns the theme, or null.</summary>
    public static ThemeProfile? ImportThemeFile(string path)
    {
        try
        {
            var theme = JsonSerializer.Deserialize<ThemeProfile>(File.ReadAllText(path));
            if (theme == null || string.IsNullOrWhiteSpace(theme.Name))
            {
                return null;
            }

            SaveCustomTheme(theme);
            return theme;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Applies a theme and remembers it as the selected one.</summary>
    public void Apply(ThemeProfile theme)
    {
        Apply(theme, save: true);
    }

    /// <summary>Re-applies the saved theme (used at startup).</summary>
    public void ApplySavedTheme()
    {
        Apply(CurrentTheme, save: false);
    }

    private void Apply(ThemeProfile theme, bool save)
    {
        // A custom accent override (set in the control centre) wins over the theme.
        var accent = string.IsNullOrEmpty(_settings.AccentColorHex)
            ? theme.AccentColorHex
            : _settings.AccentColorHex;

        WindowsLook.SetAccentColor(accent);

        int level = _settings.TransparencyLevel >= 0
            ? _settings.TransparencyLevel
            : theme.TransparencyLevel;
        TaskbarGlass.ApplyEffect(theme.TaskbarEffect, level);

        if (!string.IsNullOrEmpty(theme.WallpaperPath))
        {
            WindowsLook.SetWallpaper(theme.WallpaperPath);
        }

        _settings.SelectedThemeName = theme.Name;
        if (save)
        {
            SettingsStore.Save(_settings);
        }
    }

    /// <summary>Sets a custom accent colour (overrides the theme's accent).</summary>
    public void ApplyAccent(string hex)
    {
        WindowsLook.SetAccentColor(hex);
        _settings.AccentColorHex = hex;
        SettingsStore.Save(_settings);
    }

    /// <summary>Clears the accent override so the theme's own accent is used again.</summary>
    public void ClearAccentOverride()
    {
        _settings.AccentColorHex = string.Empty;
        SettingsStore.Save(_settings);
        Apply(CurrentTheme, save: false);
    }

    /// <summary>Restores the Windows default taskbar backdrop.</summary>
    public void RestoreDefaultTaskbar()
    {
        TaskbarGlass.Clear();
    }
}

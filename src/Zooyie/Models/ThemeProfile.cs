namespace Zooyie.Models;

/// <summary>
/// One look preset in the theme picker.
///
/// These are Zooyie's OWN presets. Their names come from the user's own
/// setup (the theme names he already uses), but the presets themselves are
/// implemented with public Windows APIs only (accent colour, wallpaper,
/// taskbar composition). They do not reproduce any third-party mod.
/// </summary>
public class ThemeProfile
{
    /// <summary>Display name, e.g. "SimplyTransparent".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>What the theme does, in plain words.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Accent colour as #RRGGBB.</summary>
    public string AccentColorHex { get; set; } = "#C4B5FD";

    /// <summary>How the taskbar should look under this theme.</summary>
    public TaskbarEffect TaskbarEffect { get; set; } = TaskbarEffect.Acrylic;

    /// <summary>0 (opaque) to 100 (fully clear). Only used by some effects.</summary>
    public int TransparencyLevel { get; set; } = 60;

    /// <summary>Optional wallpaper file for this theme. Empty = keep current wallpaper.</summary>
    public string WallpaperPath { get; set; } = string.Empty;

    /// <summary>
    /// The Explorer theme was OFF in the user's own setup, so Zooyie shows
    /// it in the picker but marks it as "not in your current setup".
    /// </summary>
    public bool WasEnabledInUserSetup { get; set; } = true;
}

/// <summary>How Zooyie draws the taskbar (public SetWindowCompositionAttribute).</summary>
public enum TaskbarEffect
{
    /// <summary>No composition change; Windows default.</summary>
    None,

    /// <summary>Fully see-through taskbar.</summary>
    Transparent,

    /// <summary>Acrylic blur behind the taskbar.</summary>
    Acrylic,

    /// <summary>Classic blur behind the taskbar.</summary>
    Blur
}

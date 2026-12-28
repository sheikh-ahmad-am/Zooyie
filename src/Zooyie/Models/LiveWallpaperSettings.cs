namespace Zooyie.Models;

/// <summary>What kind of live wallpaper is set: a video file or an animated GIF.</summary>
public enum WallpaperKind
{
    None,
    Video,
    Gif
}

/// <summary>
/// Saved at %AppData%\Zooyie\live-wallpaper.json.
/// Best effort everywhere: a corrupt file just falls back to defaults.
/// </summary>
public class LiveWallpaperSettings
{
    public string? FilePath { get; set; }
    public WallpaperKind Kind { get; set; } = WallpaperKind.None;

    /// <summary>True while a live wallpaper is active and should be re-applied on startup.</summary>
    public bool Enabled { get; set; }

    public bool RunAtStartup { get; set; }

    /// <summary>
    /// The static wallpaper path that was showing before the first live
    /// wallpaper was set. "Stop / restore" puts this back.
    /// </summary>
    public string? OriginalWallpaperPath { get; set; }

    // ---- E3: playlist / rotation / per-monitor ----

    /// <summary>Playlist files, in play order. Empty = single-file mode.</summary>
    public List<string> Playlist { get; set; } = new();

    /// <summary>True while a playlist is active and should be re-applied on startup.</summary>
    public bool PlaylistActive { get; set; }

    /// <summary>Minutes between playlist rotations. 1-1440.</summary>
    public int RotationMinutes { get; set; } = 30;

    /// <summary>One wallpaper window per monitor (each shows its own playlist file).</summary>
    public bool PerMonitorEnabled { get; set; }

    // ---- E4: auto-pause ----

    public bool AutoPauseFullscreen { get; set; }

    public bool AutoPauseOnBattery { get; set; }

    public bool AutoPauseInRdp { get; set; }

    // ---- E8: sound + screensaver ----

    /// <summary>Video wallpaper sound on (default off — muted).</summary>
    public bool SoundEnabled { get; set; }

    /// <summary>Show the live wallpaper full-screen after idle time.</summary>
    public bool ScreensaverEnabled { get; set; }

    /// <summary>Idle minutes before the screensaver shows. 1-120.</summary>
    public int ScreensaverIdleMinutes { get; set; } = 10;
}

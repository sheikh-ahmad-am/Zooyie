using System.IO;
using System.Windows.Threading;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// Auto Life Mode: watches the clock and switches the look automatically.
/// Study 06:00-16:00, Chill 16:00-22:00, Sleep 22:00-06:00 (defaults in
/// ZooyieSettings; the user can change the hours in settings.json).
/// A mode change applies the mode's accent (and wallpaper, if one is set)
/// plus the mode's own taskbar transparency (E10 per-profile opacity).
/// When dynamic transparency (E1) is on, it takes over the taskbar level
/// while a window state changes; the mode's level is the base it starts from.
/// </summary>
public class LifeModeService
{
    private readonly ZooyieSettings _settings;
    private readonly ThemeEngine _themeEngine;
    private readonly DispatcherTimer _timer;
    private string _currentModeName = string.Empty;

    public event Action<LifeMode>? ModeChanged;

    public LifeMode? CurrentMode { get; private set; }

    public string CurrentModeName => CurrentMode?.Name ?? "—";

    public LifeModeService(ZooyieSettings settings, ThemeEngine themeEngine)
    {
        _settings = settings;
        _themeEngine = themeEngine;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => CheckAndApply();
    }

    public void Start()
    {
        CheckAndApply();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
    }

    /// <summary>Forces one mode until the user clears it.</summary>
    public void SetManualMode(string modeName)
    {
        _settings.ManualLifeMode = modeName;
        SettingsStore.Save(_settings);
        CheckAndApply();
    }

    /// <summary>Goes back to automatic switching by time.</summary>
    public void ClearManualMode()
    {
        _settings.ManualLifeMode = string.Empty;
        SettingsStore.Save(_settings);
        CheckAndApply();
    }

    private void CheckAndApply()
    {
        if (!_settings.AutoLifeModeEnabled)
        {
            return;
        }

        LifeMode? mode;
        if (!string.IsNullOrEmpty(_settings.ManualLifeMode))
        {
            mode = _settings.LifeModes.FirstOrDefault(m => m.Name == _settings.ManualLifeMode);
        }
        else
        {
            mode = _settings.LifeModes.FirstOrDefault(m => m.ContainsHour(DateTime.Now.Hour));
        }

        if (mode == null)
        {
            return;
        }

        CurrentMode = mode;
        if (mode.Name == _currentModeName)
        {
            return;
        }

        _currentModeName = mode.Name;

        ApplyModeLook(mode);
        ModeChanged?.Invoke(mode);
    }

    /// <summary>Re-applies the current mode's look (accent + taskbar transparency). Used when a mode slider moves.</summary>
    public void ReapplyCurrentMode()
    {
        if (CurrentMode == null)
        {
            return;
        }

        ApplyModeLook(CurrentMode);
    }

    private void ApplyModeLook(LifeMode mode)
    {
        WindowsLook.SetAccentColor(mode.AccentColorHex);
        TaskbarGlass.ApplyEffect(_themeEngine.CurrentTheme.TaskbarEffect, mode.TransparencyLevel);
        if (!string.IsNullOrEmpty(mode.WallpaperPath) && File.Exists(mode.WallpaperPath))
        {
            WindowsLook.SetWallpaper(mode.WallpaperPath);
        }
    }
}

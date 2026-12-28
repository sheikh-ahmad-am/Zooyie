using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// E1 — Dynamic taskbar transparency (TranslucentTB model, public APIs only).
/// Watches the foreground window once a second: when a window is maximised
/// (or the Start menu is in front) the taskbar goes opaque so text stays
/// readable; when the desktop is empty it goes clear so the wallpaper shows.
/// Only re-applies when the state actually changes.
/// </summary>
public sealed class DynamicTaskbarService
{
    private readonly ThemeEngine _themeEngine;
    private readonly ZooyieSettings _settings;
    private readonly LifeModeService _lifeModeService;
    private readonly DispatcherTimer _timer;
    private bool _lastMaximized;
    private bool _started;

    public DynamicTaskbarService(ThemeEngine themeEngine, ZooyieSettings settings, LifeModeService lifeModeService)
    {
        _themeEngine = themeEngine;
        _settings = settings;
        _lifeModeService = lifeModeService;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
    }

    public bool Enabled => _settings.DynamicTransparencyEnabled;

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _lastMaximized = IsForegroundMaximizedOrStart();
        Apply(_lastMaximized);
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        _started = false;
    }

    /// <summary>Called when the toggle changes: off means "back to the saved theme".</summary>
    public void Refresh()
    {
        if (!Enabled)
        {
            _themeEngine.ApplySavedTheme();
            return;
        }

        _lastMaximized = IsForegroundMaximizedOrStart();
        Apply(_lastMaximized);
    }

    private void Tick()
    {
        if (!Enabled)
        {
            return;
        }

        bool maximized = IsForegroundMaximizedOrStart();
        if (maximized == _lastMaximized)
        {
            return;
        }

        _lastMaximized = maximized;
        Apply(maximized);
    }

    private void Apply(bool maximized)
    {
        if (!Enabled)
        {
            return;
        }

        var theme = _themeEngine.CurrentTheme;
        // Base level: the active life mode's own opacity wins (E10);
        // otherwise the saved transparency / theme level.
        int baseLevel = _settings.AutoLifeModeEnabled && _lifeModeService.CurrentMode != null
            ? _lifeModeService.CurrentMode.TransparencyLevel
            : (_settings.TransparencyLevel >= 0 ? _settings.TransparencyLevel : theme.TransparencyLevel);
        int level = maximized ? 0 : baseLevel;
        TaskbarGlass.ApplyEffect(theme.TaskbarEffect, level);
    }

    private static bool IsForegroundMaximizedOrStart()
    {
        try
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero)
            {
                return false;
            }

            // Start menu in front: its host process is StartMenuExperienceHost.
            _ = GetWindowThreadProcessId(fg, out uint pid);
            try
            {
                if (Process.GetProcessById((int)pid).ProcessName
                    .Equals("StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
                // Process went away; fall through to the maximised check.
            }

            return IsZoomed(fg);
        }
        catch
        {
            return false;
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
}

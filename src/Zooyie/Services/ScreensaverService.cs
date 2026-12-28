using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// E8 — live wallpaper as a screensaver. Watches idle time with
/// GetLastInputInfo; after the configured idle minutes, if a live
/// wallpaper is running, it shows it full-screen on top. Any mouse
/// click or key press closes it. It reuses WallpaperWindow, so the same
/// video/GIF pipeline plays — no second player to maintain.
/// </summary>
public sealed class ScreensaverService
{
    private readonly LiveWallpaperSettings _liveSettings;
    private readonly WallpaperEngine _engine;
    private readonly DispatcherTimer _idleTimer;
    private WallpaperWindow? _screensaverWindow;

    public ScreensaverService(LiveWallpaperSettings liveSettings, WallpaperEngine engine)
    {
        _liveSettings = liveSettings;
        _engine = engine;
        _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _idleTimer.Tick += (_, _) => IdleTick();
    }

    public void Start()
    {
        _idleTimer.Start();
    }

    public void Stop()
    {
        _idleTimer.Stop();
        CloseScreensaver();
    }

    /// <summary>Shows the screensaver once, for preview (ignores idle time).</summary>
    public void Preview()
    {
        ShowScreensaver();
    }

    private void IdleTick()
    {
        if (!_liveSettings.ScreensaverEnabled || _screensaverWindow != null)
        {
            return;
        }

        if (_engine.CurrentFile == null)
        {
            return;
        }

        long idleMs = IdleMilliseconds();
        long thresholdMs = Math.Clamp(_liveSettings.ScreensaverIdleMinutes, 1, 120) * 60_000L;
        if (idleMs >= thresholdMs)
        {
            ShowScreensaver();
        }
    }

    private void ShowScreensaver()
    {
        string? file = _engine.CurrentFile;
        var kind = _engine.CurrentKind;
        if (string.IsNullOrWhiteSpace(file) || kind == WallpaperKind.None)
        {
            return;
        }

        if (_screensaverWindow != null)
        {
            return;
        }

        var window = new WallpaperWindow
        {
            WindowStyle = WindowStyle.None,
            WindowState = WindowState.Maximized,
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = true
        };
        window.PreviewMouseDown += (_, _) => CloseScreensaver();
        window.PreviewKeyDown += (_, _) => CloseScreensaver();

        _screensaverWindow = window;
        window.Show();
        window.SetSoundEnabled(false);
        if (kind == WallpaperKind.Video)
        {
            window.PlayVideo(file);
        }
        else
        {
            window.PlayGif(file);
        }
    }

    private void CloseScreensaver()
    {
        if (_screensaverWindow == null)
        {
            return;
        }

        try
        {
            _screensaverWindow.StopPlayback();
            _screensaverWindow.Close();
        }
        catch
        {
            // Already gone.
        }

        _screensaverWindow = null;
    }

    private static long IdleMilliseconds()
    {
        try
        {
            var info = new LastInputInfo { cbSize = (uint)Marshal.SizeOf<LastInputInfo>() };
            if (!GetLastInputInfo(ref info))
            {
                return 0;
            }

            // Both are milliseconds since boot; unchecked subtraction
            // stays correct across the 49-day tick wrap.
            uint idle = unchecked((uint)Environment.TickCount - info.dwTime);
            return idle;
        }
        catch
        {
            return 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint cbSize;
        public uint dwTime;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInputInfo plii);
}

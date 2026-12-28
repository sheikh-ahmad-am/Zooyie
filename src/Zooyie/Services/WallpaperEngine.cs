using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// Live wallpaper engine.
///
/// How it works (public Windows technique, the same one every video-wallpaper
/// tool uses): Windows draws the desktop icons on a window of class
/// "WorkerW" that hangs off Progman. Sending Progman message 0x052C makes
/// Windows spawn a second WorkerW behind the icons; we re-parent our
/// playback window to that WorkerW, so the video/GIF plays behind the icons
/// and in front of the static wallpaper.
///
/// Video plays through WPF MediaElement (looped; muted unless the user
/// turns sound on). GIFs play by cycling GifBitmapDecoder frames on a timer
/// with each frame's own delay.
///
/// E3: playlist mode — one window per monitor (or one spanning window),
/// rotating files on a timer. E4: auto-pause on fullscreen app / battery /
/// RDP, checked every 5 seconds; auto-pause never fights a manual resume
/// for more than one check, and a manual pause is never auto-resumed.
///
/// Known risk (see README): if Explorer restarts, the WorkerW is destroyed
/// and the wallpaper window goes with it. Re-apply from the control window.
/// </summary>
public sealed class WallpaperEngine
{
    /// <summary>Raised with a human-readable status line for the control window.</summary>
    public event Action<string>? StatusChanged;

    /// <summary>Raised when playback starts or stops/pauses (true = playing).</summary>
    public event Action<bool>? PlayingChanged;

    private readonly List<WallpaperWindow> _windows = new();
    private readonly DispatcherTimer _rotationTimer;
    private readonly DispatcherTimer _autoPauseTimer;
    private bool _isPlaying;
    private bool _isPaused;
    private bool _autoPaused;
    private string? _currentFile;
    private WallpaperKind _currentKind = WallpaperKind.None;

    // E3 playlist state.
    private List<string> _playlist = new();
    private int _playlistIndex;
    private bool _playlistMode;
    private bool _perMonitor;

    public bool IsActive => _windows.Count > 0;
    public bool IsPlaying => _isPlaying && !_isPaused;
    public bool IsPaused => _isPaused;
    public string? CurrentFile => _currentFile;
    public WallpaperKind CurrentKind => _currentKind;

    /// <summary>Video wallpaper sound on (E8). Applied to every playback window.</summary>
    public bool SoundEnabled { get; private set; }

    /// <summary>E4 auto-pause switches, set from the saved settings.</summary>
    public bool AutoPauseFullscreen { get; set; }
    public bool AutoPauseOnBattery { get; set; }
    public bool AutoPauseInRdp { get; set; }

    public WallpaperEngine()
    {
        _rotationTimer = new DispatcherTimer();
        _rotationTimer.Tick += (_, _) => NextPlaylist();

        _autoPauseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _autoPauseTimer.Tick += (_, _) => AutoPauseTick();
        _autoPauseTimer.Start();
    }

    /// <summary>Decides video vs GIF from the file extension. Shared with the view-model.</summary>
    public static WallpaperKind DetectKind(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return WallpaperKind.None;
        }

        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".gif" => WallpaperKind.Gif,
            ".mp4" or ".webm" or ".mov" or ".avi" or ".mkv" or ".wmv" => WallpaperKind.Video,
            _ => WallpaperKind.None
        };
    }

    /// <summary>
    /// Starts the live wallpaper for a file. Returns false when the file is
    /// missing or the desktop WorkerW could not be found.
    /// </summary>
    public bool Start(string filePath, WallpaperKind kind)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                StatusChanged?.Invoke("File not found: " + filePath);
                return false;
            }

            if (kind == WallpaperKind.None)
            {
                StatusChanged?.Invoke("Pick a video (.mp4) or GIF file first.");
                return false;
            }

            StopInternal();
            _playlistMode = false;

            var window = CreateWindow(
                new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight),
                filePath, kind);
            if (window == null)
            {
                return false;
            }

            _windows.Add(window);
            _currentFile = filePath;
            _currentKind = kind;
            _isPlaying = true;
            _isPaused = false;
            _autoPaused = false;
            PlayingChanged?.Invoke(true);
            StatusChanged?.Invoke("Live wallpaper running: " + Path.GetFileName(filePath));
            return true;
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke("Could not start live wallpaper: " + ex.Message);
            return false;
        }
    }

    /// <summary>
    /// E3 — starts a playlist. One window per monitor when perMonitor is
    /// true and there is more than one monitor (each monitor shows its own
    /// playlist file); otherwise one window spanning the virtual screen.
    /// Files rotate every rotationMinutes minutes.
    /// </summary>
    public bool StartPlaylist(IReadOnlyList<string> files, int rotationMinutes, bool perMonitor)
    {
        try
        {
            var playable = files
                .Where(f => !string.IsNullOrWhiteSpace(f) && File.Exists(f) && DetectKind(f) != WallpaperKind.None)
                .ToList();
            if (playable.Count == 0)
            {
                StatusChanged?.Invoke("Playlist has no playable files. Add an .mp4, .webm or .gif file.");
                return false;
            }

            StopInternal();
            _playlist = playable;
            _playlistIndex = 0;
            _playlistMode = true;
            _perMonitor = perMonitor && System.Windows.Forms.Screen.AllScreens.Length > 1;

            if (_perMonitor)
            {
                var screens = System.Windows.Forms.Screen.AllScreens;
                for (int i = 0; i < screens.Length; i++)
                {
                    var bounds = screens[i].Bounds;
                    string file = PlaylistFileForWindow(i);
                    var window = CreateWindow(
                        new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height),
                        file, DetectKind(file));
                    if (window == null)
                    {
                        StopInternal();
                        return false;
                    }

                    _windows.Add(window);
                }
            }
            else
            {
                string file = PlaylistFileForWindow(0);
                var window = CreateWindow(
                    new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                        SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight),
                    file, DetectKind(file));
                if (window == null)
                {
                    return false;
                }

                _windows.Add(window);
            }

            _currentFile = PlaylistFileForWindow(0);
            _currentKind = DetectKind(_currentFile);
            _isPlaying = true;
            _isPaused = false;
            _autoPaused = false;

            _rotationTimer.Interval = TimeSpan.FromMinutes(Math.Clamp(rotationMinutes, 1, 1440));
            _rotationTimer.Start();

            PlayingChanged?.Invoke(true);
            StatusChanged?.Invoke($"Playlist running: {playable.Count} files, rotating every {Math.Clamp(rotationMinutes, 1, 1440)} min.");
            return true;
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke("Could not start playlist: " + ex.Message);
            return false;
        }
    }

    /// <summary>E3 — jumps the playlist to the next file now.</summary>
    public void NextPlaylist()
    {
        if (!_playlistMode || _playlist.Count == 0 || _windows.Count == 0)
        {
            return;
        }

        _playlistIndex = (_playlistIndex + 1) % _playlist.Count;
        for (int i = 0; i < _windows.Count; i++)
        {
            string file = PlaylistFileForWindow(i);
            PlayOn(_windows[i], file, DetectKind(file));
        }

        _currentFile = PlaylistFileForWindow(0);
        _currentKind = DetectKind(_currentFile);
        StatusChanged?.Invoke("Playlist: now playing " + Path.GetFileName(_currentFile));
    }

    private string PlaylistFileForWindow(int windowIndex)
    {
        if (_playlist.Count == 0)
        {
            return string.Empty;
        }

        int index = _perMonitor
            ? (_playlistIndex + windowIndex) % _playlist.Count
            : _playlistIndex % _playlist.Count;
        return _playlist[index];
    }

    /// <summary>E8 — turns video sound on/off on every playback window.</summary>
    public void SetSoundEnabled(bool enabled)
    {
        SoundEnabled = enabled;
        foreach (var window in _windows)
        {
            window.SetSoundEnabled(enabled);
        }
    }

    public void Pause()
    {
        if (_windows.Count == 0 || !_isPlaying || _isPaused)
        {
            return;
        }

        foreach (var window in _windows)
        {
            window.PausePlayback();
        }

        _isPaused = true;
        _autoPaused = false; // a manual pause is the user's, never auto-resumed
        PlayingChanged?.Invoke(false);
        StatusChanged?.Invoke("Paused: " + Path.GetFileName(_currentFile ?? string.Empty));
    }

    public void Resume()
    {
        if (_windows.Count == 0 || !_isPlaying || !_isPaused)
        {
            return;
        }

        foreach (var window in _windows)
        {
            window.ResumePlayback();
        }

        _isPaused = false;
        _autoPaused = false;
        PlayingChanged?.Invoke(true);
        StatusChanged?.Invoke("Playing: " + Path.GetFileName(_currentFile ?? string.Empty));
    }

    /// <summary>
    /// Removes the live wallpaper window(s). The static wallpaper underneath
    /// was never changed, so it simply shows again.
    /// </summary>
    public void Stop()
    {
        StopInternal();
        PlayingChanged?.Invoke(false);
    }

    private void StopInternal()
    {
        _rotationTimer.Stop();
        foreach (var window in _windows)
        {
            try
            {
                window.StopPlayback();
                window.Close();
            }
            catch
            {
                // Already gone.
            }
        }

        _windows.Clear();
        _isPlaying = false;
        _isPaused = false;
        _autoPaused = false;
        _currentFile = null;
        _currentKind = WallpaperKind.None;
        _playlistMode = false;
    }

    /// <summary>Creates one playback window parented behind the desktop icons, or null on failure.</summary>
    private WallpaperWindow? CreateWindow(Rect bounds, string file, WallpaperKind kind)
    {
        var window = new WallpaperWindow();
        window.MediaFailed += message => StatusChanged?.Invoke("Video error: " + message);

        window.Left = bounds.Left;
        window.Top = bounds.Top;
        window.Width = bounds.Width;
        window.Height = bounds.Height;

        // Start invisible so the window never flashes on screen,
        // then reveal it once it is parented behind the icons.
        window.Opacity = 0;
        window.Show();

        IntPtr workerW = FindWallpaperWorkerW();
        if (workerW == IntPtr.Zero)
        {
            StatusChanged?.Invoke(
                "Could not find the desktop WorkerW window. " +
                "Restart Explorer and press 'Set as live wallpaper' again.");
            window.Close();
            return null;
        }

        var helper = new WindowInteropHelper(window);
        SetParent(helper.Handle, workerW);
        SetWindowPos(helper.Handle, IntPtr.Zero,
            (int)bounds.Left, (int)bounds.Top, (int)bounds.Width, (int)bounds.Height,
            SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        window.Opacity = 1;

        PlayOn(window, file, kind);
        window.SetSoundEnabled(SoundEnabled);
        return window;
    }

    private static void PlayOn(WallpaperWindow window, string file, WallpaperKind kind)
    {
        if (kind == WallpaperKind.Video)
        {
            window.PlayVideo(file);
        }
        else
        {
            window.PlayGif(file);
        }
    }

    // ---- E4: auto-pause ----

    private void AutoPauseTick()
    {
        if (!_isPlaying || _windows.Count == 0)
        {
            return;
        }

        bool condition =
            (AutoPauseFullscreen && IsForegroundFullscreen()) ||
            (AutoPauseOnBattery && IsOnBattery()) ||
            (AutoPauseInRdp && IsRemoteSession());

        if (condition && !_isPaused)
        {
            foreach (var window in _windows)
            {
                window.PausePlayback();
            }

            _isPaused = true;
            _autoPaused = true;
            PlayingChanged?.Invoke(false);
            StatusChanged?.Invoke("Auto-paused live wallpaper (fullscreen app, battery, or remote session).");
        }
        else if (!condition && _autoPaused)
        {
            foreach (var window in _windows)
            {
                window.ResumePlayback();
            }

            _isPaused = false;
            _autoPaused = false;
            PlayingChanged?.Invoke(true);
            StatusChanged?.Invoke("Resumed: " + Path.GetFileName(_currentFile ?? string.Empty));
        }
    }

    private static bool IsForegroundFullscreen()
    {
        try
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero)
            {
                return false;
            }

            if (!GetWindowRect(fg, out WinRect rect))
            {
                return false;
            }

            IntPtr monitor = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
            var info = new MonitorInfo { cbSize = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                return false;
            }

            var screen = info.rcMonitor;
            return rect.Left <= screen.Left && rect.Top <= screen.Top
                && rect.Right >= screen.Right && rect.Bottom >= screen.Bottom;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsOnBattery()
    {
        try
        {
            if (!GetSystemPowerStatus(out SystemPowerStatus status))
            {
                return false;
            }

            // ACLineStatus: 0 = offline (battery), 1 = online, 255 = unknown.
            return status.ACLineStatus == 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsRemoteSession()
    {
        try
        {
            return GetSystemMetrics(SM_REMOTESESSION) != 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Reads the static wallpaper path Windows currently has set.</summary>
    public static string? GetCurrentStaticWallpaperPath()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", false);
            var value = key?.GetValue("Wallpaper") as string;
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Sets the static desktop wallpaper back to a saved path.</summary>
    public static void RestoreStaticWallpaper(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, path,
                SPIF_UPDATEINIFILE | SPIF_SENDWININICHANGE);
        }
        catch
        {
            // Best effort: the live window is already gone, so the old
            // static wallpaper shows anyway.
        }
    }

    /// <summary>
    /// Finds the WorkerW that sits behind the desktop icons:
    /// ask Progman to spawn one (0x052C), then take the WorkerW that comes
    /// right after the window holding SHELLDLL_DefView (the icons).
    /// Explorer spawns that second WorkerW asynchronously, so one look right
    /// after the message is not enough — retry for ~2 seconds before giving up.
    /// </summary>
    private static IntPtr FindWallpaperWorkerW()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        for (int attempt = 0; attempt < 8; attempt++)
        {
            SendMessageTimeout(progman, WM_SPAWN_WORKERW, IntPtr.Zero, IntPtr.Zero,
                SMTO_NORMAL, 1000, out _);

            IntPtr found = IntPtr.Zero;
            EnumWindows((hWnd, lParam) =>
            {
                IntPtr shellView = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (shellView != IntPtr.Zero)
                {
                    found = FindWindowEx(IntPtr.Zero, hWnd, "WorkerW", null);
                    return false; // stop enumerating
                }

                return true;
            }, IntPtr.Zero);

            if (found != IntPtr.Zero)
            {
                return found;
            }

            Thread.Sleep(250);
        }

        return IntPtr.Zero;
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    private const uint WM_SPAWN_WORKERW = 0x052C;
    private const uint SMTO_NORMAL = 0x0000;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SPI_SETDESKWALLPAPER = 0x0014;
    private const uint SPIF_UPDATEINIFILE = 0x01;
    private const uint SPIF_SENDWININICHANGE = 0x02;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const int SM_REMOTESESSION = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct WinRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MonitorInfo
    {
        public uint cbSize;
        public WinRect rcMonitor;
        public WinRect rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam,
        IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter,
        string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam,
        string? pvParam, uint fWinIni);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out WinRect lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus lpSystemPowerStatus);
}

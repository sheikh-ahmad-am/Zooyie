using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// Window Modifier: lists the running top-level windows and tweaks one:
/// transparency (layered-window alpha) and always-on-top.
///
/// E2: DWM backdrop (Mica / Acrylic / Tabbed) + corner style per window.
/// E6: snap presets, Ctrl+Alt+T foreground toggle, restore-all safety net.
///
/// Public Win32 only. Elevated / protected windows refuse the calls —
/// that is reported in the status line, not hidden. Windows Zooyie layered
/// itself are remembered, so Restore can put back the original style.
/// </summary>
public static class WindowModifierService
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TOPMOST = 0x00000008;
    private const uint LWA_ALPHA = 0x00000002;

    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private static readonly IntPtr HWND_NOTOPMOST = new(-2);
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;

    // DwmSetWindowAttribute attributes (public DWM API).
    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;

    // Backdrop values for DWMWA_SYSTEMBACKDROP_TYPE.
    private const int DWMSBT_AUTO = 0;
    private const int DWMSBT_NONE = 1;
    private const int DWMSBT_MAIN = 2;      // Mica
    private const int DWMSBT_TRANSIENT = 3; // Acrylic
    private const int DWMSBT_TABBED = 4;    // Tabbed

    // Corner values for DWMWA_WINDOW_CORNER_PREFERENCE.
    private const int DWMWCP_DEFAULT = 0;
    private const int DWMWCP_DONOTROUND = 1;
    private const int DWMWCP_ROUND = 2;
    private const int DWMWCP_ROUNDSMALL = 3;

    // Original extended styles of windows we layered ourselves.
    private static readonly Dictionary<IntPtr, int> OriginalExStyle = new();

    // Every window Zooyie changed (opacity, topmost, backdrop, corners),
    // so Restore All can put them all back. Entries are pruned when a
    // window no longer exists.
    private static readonly HashSet<IntPtr> ModifiedWindows = new();

    /// <summary>Visible top-level windows with a title, except Zooyie's own.</summary>
    public static List<WindowInfo> ListWindows()
    {
        uint ownPid = (uint)Environment.ProcessId;
        var result = new List<WindowInfo>();

        EnumWindows((hWnd, _) =>
        {
            try
            {
                if (!IsWindowVisible(hWnd))
                {
                    return true;
                }

                int length = GetWindowTextLength(hWnd);
                if (length == 0)
                {
                    return true;
                }

                _ = GetWindowThreadProcessId(hWnd, out uint pid);
                if ((nint)pid == (nint)ownPid)
                {
                    return true;
                }

                var sb = new StringBuilder(length + 1);
                _ = GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString();
                if (string.IsNullOrWhiteSpace(title))
                {
                    return true;
                }

                string process = "?";
                try
                {
                    process = Process.GetProcessById((int)pid).ProcessName;
                }
                catch
                {
                    // Process went away; keep the window with an unknown process.
                }

                result.Add(new WindowInfo
                {
                    Hwnd = hWnd,
                    Title = title.Trim(),
                    ProcessName = process
                });
            }
            catch
            {
                // One bad window must not kill the whole list.
            }

            return true;
        }, IntPtr.Zero);

        result.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    /// <summary>Current opacity (0-100), topmost state, and whether the window is layered.</summary>
    public static (int Opacity, bool Topmost, bool Layered) GetState(IntPtr hWnd)
    {
        int ex = GetWindowLong(hWnd, GWL_EXSTYLE);
        bool topmost = (ex & WS_EX_TOPMOST) != 0;
        bool layered = (ex & WS_EX_LAYERED) != 0;

        byte alpha = 255;
        if (layered)
        {
            _ = GetLayeredWindowAttributes(hWnd, out _, out alpha, out _);
        }

        int opacity = (int)Math.Round(alpha / 255.0 * 100);
        return (opacity, topmost, layered);
    }

    /// <summary>Sets the window's opacity (30-100). Adds the layered style if needed.</summary>
    public static bool TrySetOpacity(IntPtr hWnd, int opacityPercent, out string error)
    {
        error = string.Empty;
        try
        {
            int ex = GetWindowLong(hWnd, GWL_EXSTYLE);
            if ((ex & WS_EX_LAYERED) == 0)
            {
                if (!OriginalExStyle.ContainsKey(hWnd))
                {
                    OriginalExStyle[hWnd] = ex;
                }

                SetLastError(0);
                if (SetWindowLong(hWnd, GWL_EXSTYLE, ex | WS_EX_LAYERED) == 0
                    && Marshal.GetLastWin32Error() != 0)
                {
                    error = "Windows refused — probably an elevated (admin) window.";
                    return false;
                }
            }

            byte alpha = (byte)Math.Clamp((int)Math.Round(opacityPercent / 100.0 * 255), 0, 255);
            if (!SetLayeredWindowAttributes(hWnd, 0, alpha, LWA_ALPHA))
            {
                error = "Windows refused — probably an elevated (admin) window.";
                return false;
            }

            ModifiedWindows.Add(hWnd);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Pins the window on top (or back to normal).</summary>
    public static bool TrySetTopmost(IntPtr hWnd, bool topmost, out string error)
    {
        error = string.Empty;
        try
        {
            bool ok = SetWindowPos(hWnd, topmost ? HWND_TOPMOST : HWND_NOTOPMOST,
                0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            if (!ok)
            {
                error = "Windows refused — probably an elevated (admin) window.";
            }
            else
            {
                ModifiedWindows.Add(hWnd);
            }

            return ok;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Undoes everything Zooyie did to the window: opacity back to 100, layered style removed, topmost cleared, backdrop + corners back to default.</summary>
    public static bool TryRestore(IntPtr hWnd, out string error)
    {
        error = string.Empty;
        try
        {
            _ = SetWindowPos(hWnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            if (OriginalExStyle.TryGetValue(hWnd, out int original))
            {
                _ = SetWindowLong(hWnd, GWL_EXSTYLE, original);
                OriginalExStyle.Remove(hWnd);
            }
            else
            {
                // We never layered it; just make sure it is fully opaque.
                _ = SetLayeredWindowAttributes(hWnd, 0, 255, LWA_ALPHA);
            }

            // Backdrop + corners back to Windows' own choice (best effort).
            TrySetBackdropRaw(hWnd, DWMSBT_AUTO);
            TrySetCornerRaw(hWnd, DWMWCP_DEFAULT);
            ModifiedWindows.Remove(hWnd);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// E2 — DWM backdrop for one window: "None" (off), "Mica", "Acrylic"
    /// or "Tabbed". Same backdrop Windows 11 gives its own apps. Some apps
    /// ignore it; that is reported, not hidden.
    /// </summary>
    public static bool TrySetBackdrop(IntPtr hWnd, string backdrop, out string error)
    {
        error = string.Empty;
        int value = backdrop switch
        {
            "Mica" => DWMSBT_MAIN,
            "Acrylic" => DWMSBT_TRANSIENT,
            "Tabbed" => DWMSBT_TABBED,
            _ => DWMSBT_NONE
        };

        if (!TrySetBackdropRaw(hWnd, value))
        {
            error = "Windows refused — this app does not take a DWM backdrop.";
            return false;
        }

        ModifiedWindows.Add(hWnd);
        return true;
    }

    /// <summary>E2 — corner style for one window: "Default", "Square", "Round" or "Small round".</summary>
    public static bool TrySetCornerPreference(IntPtr hWnd, string corner, out string error)
    {
        error = string.Empty;
        int value = corner switch
        {
            "Square" => DWMWCP_DONOTROUND,
            "Round" => DWMWCP_ROUND,
            "Small round" => DWMWCP_ROUNDSMALL,
            _ => DWMWCP_DEFAULT
        };

        if (!TrySetCornerRaw(hWnd, value))
        {
            error = "Windows refused — this app does not take a corner preference.";
            return false;
        }

        ModifiedWindows.Add(hWnd);
        return true;
    }

    /// <summary>
    /// E6 — snap presets for one window: "Left" / "Right" (half the monitor's
    /// work area), "Maximise", "Centre" (half-size, centred).
    /// </summary>
    public static bool TrySnap(IntPtr hWnd, string preset, out string error)
    {
        error = string.Empty;
        try
        {
            if (preset == "Maximise")
            {
                if (!ShowWindow(hWnd, SW_MAXIMIZE))
                {
                    error = "Windows refused to maximise this window.";
                    return false;
                }

                return true;
            }

            _ = ShowWindow(hWnd, SW_RESTORE);

            IntPtr monitor = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
            var info = new MonitorInfo { cbSize = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref info))
            {
                error = "Could not find this window's monitor.";
                return false;
            }

            var work = info.rcWork;
            int w = work.Right - work.Left;
            int h = work.Bottom - work.Top;
            int x = work.Left, y = work.Top, cw = w, ch = h;

            switch (preset)
            {
                case "Left":
                    cw = w / 2;
                    break;
                case "Right":
                    x = work.Left + w / 2;
                    cw = w - w / 2;
                    break;
                case "Centre":
                    cw = w / 2;
                    ch = h / 2;
                    x = work.Left + w / 4;
                    y = work.Top + h / 4;
                    break;
                default:
                    error = "Unknown snap preset: " + preset;
                    return false;
            }

            if (!SetWindowPos(hWnd, IntPtr.Zero, x, y, cw, ch, SWP_NOACTIVATE | SWP_SHOWWINDOW))
            {
                error = "Windows refused — probably an elevated (admin) window.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// E6 — Ctrl+Alt+T: toggles always-on-top for the window in front,
    /// anywhere in Windows. Returns whether it worked, the window title,
    /// and whether the window is on top now. Zooyie's own windows are skipped.
    /// </summary>
    public static (bool Ok, string Title, bool NowTopmost) ToggleTopmostForeground()
    {
        try
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero)
            {
                return (false, string.Empty, false);
            }

            _ = GetWindowThreadProcessId(fg, out uint pid);
            if (pid == (uint)Environment.ProcessId)
            {
                return (false, "Zooyie", false);
            }

            int length = GetWindowTextLength(fg);
            string title = string.Empty;
            if (length > 0)
            {
                var sb = new StringBuilder(length + 1);
                _ = GetWindowText(fg, sb, sb.Capacity);
                title = sb.ToString().Trim();
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                return (false, string.Empty, false);
            }

            var state = GetState(fg);
            bool nowTopmost = !state.Topmost;
            bool ok = TrySetTopmost(fg, nowTopmost, out _);
            return (ok, title, ok && nowTopmost);
        }
        catch
        {
            return (false, string.Empty, false);
        }
    }

    /// <summary>
    /// E10 — "Restore all" safety net: restores every window Zooyie changed
    /// (opacity, topmost, backdrop, corners). Returns how many were restored.
    /// Windows that no longer exist are pruned silently.
    /// </summary>
    public static int RestoreAllWindows()
    {
        int restored = 0;
        var targets = ModifiedWindows.ToArray();
        foreach (var hWnd in targets)
        {
            if (!IsWindow(hWnd))
            {
                ModifiedWindows.Remove(hWnd);
                continue;
            }

            if (TryRestore(hWnd, out _))
            {
                restored++;
            }
        }

        return restored;
    }

    private static bool TrySetBackdropRaw(IntPtr hWnd, int value)
    {
        try
        {
            return DwmSetWindowAttribute(hWnd, DWMWA_SYSTEMBACKDROP_TYPE, ref value, Marshal.SizeOf<int>()) == 0;
        }
        catch
        {
            return false;
        }
    }

    private static bool TrySetCornerRaw(IntPtr hWnd, int value)
    {
        try
        {
            return DwmSetWindowAttribute(hWnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref value, Marshal.SizeOf<int>()) == 0;
        }
        catch
        {
            return false;
        }
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    // Snap support (E6).
    private const int SW_RESTORE = 9;
    private const int SW_MAXIMIZE = 3;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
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
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetLayeredWindowAttributes(IntPtr hwnd, out uint pcrKey, out byte pbAlpha, out uint pdwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int x, int y, int cx, int cy, uint uFlags);

    [DllImport("kernel32.dll")]
    private static extern void SetLastError(uint dwErrCode);
}

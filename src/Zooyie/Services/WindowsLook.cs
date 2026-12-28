using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace Zooyie.Services;

/// <summary>
/// Windows-native look changes using only public, documented APIs:
/// wallpaper (SystemParametersInfo), accent colour and transparency
/// (HKCU registry keys Windows itself reads), taskbar alignment
/// (Explorer\Advanced), and an optional Mica backdrop for Zooyie's own
/// windows (DwmSetWindowAttribute).
///
/// What this does NOT do: it does not restyle the Start menu, the
/// notification centre, or Explorer the way shell-hook tools do.
/// Those need shell hooks, which are out of scope for Zooyie v1 (see README).
/// </summary>
public static class WindowsLook
{
    private const uint SPI_SETDESKWALLPAPER = 0x0014;
    private const uint SPIF_UPDATEINIFILE = 0x01;
    private const uint SPIF_SENDWININICHANGE = 0x02;
    private const uint WM_SETTINGCHANGE = 0x001A;
    private const uint SMTO_ABORTIFHUNG = 0x0002;

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint msg, IntPtr wParam, string lParam,
        uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
    private const int DWMSBT_MAINWINDOW = 2; // Mica

    /// <summary>Sets the desktop wallpaper. Path must be a real image file.</summary>
    public static bool SetWallpaper(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return false;
        }

        return SystemParametersInfo(
            SPI_SETDESKWALLPAPER, 0, path,
            SPIF_UPDATEINIFILE | SPIF_SENDWININICHANGE);
    }

    /// <summary>
    /// Sets the Windows accent colour from #RRGGBB.
    /// Windows stores it as a DWORD in AABBGGRR order.
    /// </summary>
    public static void SetAccentColor(string hex)
    {
        try
        {
            uint abgr = HexToAbgr(hex);
            using var dwm = Registry.CurrentUser.CreateSubKey(@"SOFTWARE\Microsoft\Windows\DWM");
            // DWord needs an int: the accent DWORD is always >= 0xFF000000,
            // so a uint overflows int and SetValue throws. unchecked keeps
            // the exact 32 bits Windows reads.
            dwm?.SetValue("AccentColor", unchecked((int)abgr), RegistryValueKind.DWord);
            dwm?.SetValue("ColorPrevalence", 1, RegistryValueKind.DWord);

            using var personalize = Registry.CurrentUser.CreateSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            personalize?.SetValue("ColorPrevalence", 1, RegistryValueKind.DWord);

            BroadcastSettingChange();
        }
        catch
        {
            // Accent colour is cosmetic; never kill the app over it.
        }
    }

    /// <summary>Turns Windows transparency effects on or off.</summary>
    public static void SetTransparencyEnabled(bool enabled)
    {
        try
        {
            using var personalize = Registry.CurrentUser.CreateSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            personalize?.SetValue("EnableTransparency", enabled ? 1 : 0, RegistryValueKind.DWord);
        }
        catch
        {
            // Best effort.
        }

        BroadcastSettingChange();
    }

    /// <summary>Taskbar buttons: "left" or "center".</summary>
    public static void SetTaskbarAlignment(string alignment)
    {
        try
        {
            using var advanced = Registry.CurrentUser.CreateSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
            advanced?.SetValue("TaskbarAl", alignment == "left" ? 0 : 1, RegistryValueKind.DWord);
        }
        catch
        {
            // Best effort; Explorer picks the value up on next read.
        }

        BroadcastSettingChange();
    }

    /// <summary>Tries to give one of Zooyie's own windows a Mica backdrop. Never throws.</summary>
    public static void TryEnableMica(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            int backdrop = DWMSBT_MAINWINDOW;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
        }
        catch
        {
            // Mica is cosmetic; ignore failures (older Windows, remote desktop, ...).
        }
    }

    /// <summary>Tells running apps (including Explorer) that a setting changed.</summary>
    public static void BroadcastSettingChange()
    {
        try
        {
            _ = SendMessageTimeout(
                new IntPtr(0xFFFF), WM_SETTINGCHANGE, IntPtr.Zero, "ImmersiveColorSet",
                SMTO_ABORTIFHUNG, 500, out _);
        }
        catch
        {
            // Best effort.
        }
    }

    /// <summary>Converts #RRGGBB to the AABBGGRR DWORD Windows expects.</summary>
    public static uint HexToAbgr(string hex)
    {
        var clean = hex.Trim().TrimStart('#');
        if (clean.Length != 6)
        {
            // Fall back to the Zooyie lilac accent.
            clean = "C4B5FD";
        }

        int r = Convert.ToInt32(clean.Substring(0, 2), 16);
        int g = Convert.ToInt32(clean.Substring(2, 2), 16);
        int b = Convert.ToInt32(clean.Substring(4, 2), 16);
        return 0xFF000000u | ((uint)b << 16) | ((uint)g << 8) | (uint)r;
    }
}

using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Zooyie.Services;

/// <summary>
/// The system-tray icon. Zooyie lives here: closing the control centre
/// hides it, it does not quit. Double-click opens the control centre.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _icon;

    public TrayIconService(
        Action onOpenControlCentre,
        Action onToggleFloatingZoya,
        Action onToggleTicker,
        Action onTogglePauseLiveWallpaper,
        Action onStopLiveWallpaper,
        Action onRestoreAll,
        Action onQuit)
    {
        _icon = new NotifyIcon
        {
            Text = "Zooyie",
            Visible = true
        };

        // Use the app's own icon (zooyie.ico, set as ApplicationIcon).
        var exe = Process.GetCurrentProcess().MainModule?.FileName;
        if (!string.IsNullOrEmpty(exe))
        {
            var extracted = Icon.ExtractAssociatedIcon(exe);
            if (extracted != null)
            {
                _icon.Icon = extracted;
            }
        }

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Zooyie control centre", null, (_, _) => onOpenControlCentre());
        menu.Items.Add("Toggle Floating Zoya", null, (_, _) => onToggleFloatingZoya());
        menu.Items.Add("Toggle Live Ticker", null, (_, _) => onToggleTicker());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Pause / resume live wallpaper", null, (_, _) => onTogglePauseLiveWallpaper());
        menu.Items.Add("Stop live wallpaper", null, (_, _) => onStopLiveWallpaper());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Restore all (safety net)", null, (_, _) => onRestoreAll());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit Zooyie", null, (_, _) => onQuit());

        _icon.ContextMenuStrip = menu;
        _icon.DoubleClick += (_, _) => onOpenControlCentre();
    }

    public void ShowBalloon(string title, string message)
    {
        _icon.ShowBalloonTip(3000, title, message, ToolTipIcon.Info);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}

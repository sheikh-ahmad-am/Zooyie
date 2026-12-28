using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Zooyie.Services;
using Zooyie.ViewModels;

namespace Zooyie;

/// <summary>
/// The Zooyie control centre. Closing it hides it to the system tray;
/// Zooyie keeps running. Quit only from the tray menu or the Quit button.
/// Minimising hides it to the tray too, when "Minimise to tray" is on.
///
/// E6: Ctrl+Alt+T toggles always-on-top for the window in front,
/// anywhere in Windows.
/// </summary>
public partial class MainWindow : Window
{
    private const int WM_HOTKEY = 0x0312;
    private const int HOTKEY_ID_TOPMOST = 1;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint VK_T = 0x54;

    private readonly MainViewModel _viewModel;
    private HwndSource? _hwndSource;

    public MainWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            WindowsLook.TryEnableMica(this);
            RegisterTopmostHotkey();
        };

        _viewModel.RequestChooseLiveWallpaperFile += callback =>
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Choose a live wallpaper",
                Filter = "Video files (*.mp4;*.webm)|*.mp4;*.webm|Animated GIF (*.gif)|*.gif|All files (*.*)|*.*",
                CheckFileExists = true
            };

            bool? result = dialog.ShowDialog(this);
            callback(result == true ? dialog.FileName : null);
        };
    }

    /// <summary>Shows the window (from the tray or the floating companion) and brings it forward.</summary>
    public void ShowAndFocus()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Focus();
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);

        // E6: minimise-to-tray — hide instead of sitting on the taskbar.
        if (WindowState == WindowState.Minimized && _viewModel.MinimizeToTray && !((App)System.Windows.Application.Current).IsQuitting)
        {
            Hide();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!((App)System.Windows.Application.Current).IsQuitting)
        {
            // Hide to tray instead of closing.
            e.Cancel = true;
            Hide();
            return;
        }

        UnregisterTopmostHotkey();
        base.OnClosing(e);
    }

    private void RegisterTopmostHotkey()
    {
        try
        {
            _hwndSource = (HwndSource)PresentationSource.FromVisual(this);
            if (_hwndSource == null)
            {
                return;
            }

            _hwndSource.AddHook(WndProc);
            RegisterHotKey(_hwndSource.Handle, HOTKEY_ID_TOPMOST, MOD_CONTROL | MOD_ALT, VK_T);
        }
        catch
        {
            // No hotkey is better than a crash: the toggle still exists
            // on the Window Modifier tab.
        }
    }

    private void UnregisterTopmostHotkey()
    {
        try
        {
            if (_hwndSource != null)
            {
                _hwndSource.RemoveHook(WndProc);
                UnregisterHotKey(_hwndSource.Handle, HOTKEY_ID_TOPMOST);
                _hwndSource = null;
            }
        }
        catch
        {
            // Best effort on shutdown.
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID_TOPMOST)
        {
            var (ok, title, nowTopmost) = WindowModifierService.ToggleTopmostForeground();
            _viewModel.StatusMessage = ok
                ? (nowTopmost
                    ? $"'{title}' is now always on top. (Ctrl+Alt+T)"
                    : $"'{title}' is back to normal. (Ctrl+Alt+T)")
                : string.IsNullOrWhiteSpace(title)
                    ? "Ctrl+Alt+T: no window in front to pin."
                    : $"Ctrl+Alt+T: could not pin '{title}'.";
            handled = true;
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}

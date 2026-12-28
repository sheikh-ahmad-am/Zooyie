using System.IO;
using System.Threading;
using System.Windows;
using Zooyie.Services;
using Zooyie.ViewModels;

namespace Zooyie;

/// <summary>
/// Zooyie application entry point — one app, one EXE.
/// Single instance: a named mutex makes sure only one copy runs at a time.
/// The app lives in the system tray; closing the control centre hides it,
/// it does not quit. Quit only from the tray menu (or the Quit button).
/// On startup it re-applies the saved theme, the saved live wallpaper
/// (or playlist), and starts the background services: Auto Life Mode,
/// the ticker, dynamic transparency, the screensaver watcher, widgets.
/// </summary>
public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private TrayIconService? _tray;
    private MainWindow? _mainWindow;
    private FloatingZoyaWindow? _floatingZoya;
    private TickerWindow? _tickerWindow;
    private WidgetsWindow? _widgetsWindow;
    private LifeModeService? _lifeModeService;
    private TickerService? _tickerService;
    private WallpaperEngine? _wallpaperEngine;
    private DynamicTaskbarService? _dynamicTaskbarService;
    private ScreensaverService? _screensaverService;
    private MainViewModel? _viewModel;

    /// <summary>True once a real quit has been requested (tray menu / Quit button).</summary>
    internal bool IsQuitting { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Crash logging first: if anything below dies, the exact error
        // lands in crash.log next to the EXE instead of vanishing silently.
        AppDomain.CurrentDomain.UnhandledException += (_, e2) =>
        {
            if (e2.ExceptionObject is Exception ex)
            {
                CrashLog.Log(ex, "Unhandled exception");
            }
        };
        DispatcherUnhandledException += (_, e2) =>
        {
            CrashLog.Log(e2.Exception, "Dispatcher exception");
            System.Windows.MessageBox.Show(
                $"Zooyie hit a problem:\n{e2.Exception.GetType().Name}: {e2.Exception.Message}\n\nThe full error was saved to crash.log next to Zooyie.exe.",
                "Zooyie", MessageBoxButton.OK, MessageBoxImage.Error);
            e2.Handled = true;
        };

        try
        {
            var singleInstanceMutex = new Mutex(true, "Zooyie-Single-Instance-Mutex", out bool createdNew);
            if (!createdNew)
            {
                // Another Zooyie is already running. Just quit quietly.
                // Do NOT keep the mutex: this instance never owned it, and
                // OnExit's ReleaseMutex would throw "called from an
                // unsynchronized block of code" on a mutex it doesn't own.
                Shutdown();
                return;
            }

            _singleInstanceMutex = singleInstanceMutex;

            var settings = SettingsStore.Load();
            var liveSettings = LiveWallpaperSettingsStore.Load();

            // The registry is the truth for "run at startup": if the EXE moved,
            // the checkbox follows what Windows actually has.
            liveSettings.RunAtStartup = StartupService.IsEnabled();

            var themeEngine = new ThemeEngine(settings);

            _tickerService = new TickerService();
            _lifeModeService = new LifeModeService(settings, themeEngine);
            _wallpaperEngine = new WallpaperEngine();
            _dynamicTaskbarService = new DynamicTaskbarService(themeEngine, settings, _lifeModeService);
            _screensaverService = new ScreensaverService(liveSettings, _wallpaperEngine);

            _viewModel = new MainViewModel(
                settings, liveSettings, themeEngine,
                _lifeModeService, _tickerService, _wallpaperEngine,
                _dynamicTaskbarService, _screensaverService);
            _mainWindow = new MainWindow(_viewModel);

            _floatingZoya = new FloatingZoyaWindow(_viewModel, settings);
            _tickerWindow = new TickerWindow(_tickerService, _viewModel);
            _widgetsWindow = new WidgetsWindow(_viewModel, settings, _tickerService);

            // The view-model asks for window changes through events; App owns the windows.
            _viewModel.RequestShowFloatingZoya += () => _floatingZoya?.Show();
            _viewModel.RequestHideFloatingZoya += () => _floatingZoya?.Hide();
            _viewModel.RequestShowTicker += () => _tickerWindow?.Show();
            _viewModel.RequestHideTicker += () => _tickerWindow?.Hide();
            _viewModel.RequestShowWidgets += () => _widgetsWindow?.Show();
            _viewModel.RequestHideWidgets += () => _widgetsWindow?.Hide();
            _viewModel.RequestShowMainWindow += () => _mainWindow?.ShowAndFocus();

            _tray = new TrayIconService(
                onOpenControlCentre: () => _mainWindow.ShowAndFocus(),
                onToggleFloatingZoya: () => _viewModel.ToggleFloatingZoyaCommand.Execute(null),
                onToggleTicker: () => _viewModel.ToggleTickerCommand.Execute(null),
                onTogglePauseLiveWallpaper: () => _viewModel.ToggleLivePauseFromTray(),
                onStopLiveWallpaper: () => _viewModel.StopLiveWallpaperFromTray(),
                onRestoreAll: () => _viewModel.RestoreAllCommand.Execute(null),
                onQuit: () => Quit());

            // Apply the saved theme on startup, so the look survives a reboot.
            themeEngine.ApplySavedTheme();

            if (settings.FloatingZoyaEnabled)
            {
                _floatingZoya.Show();
            }

            if (settings.TickerEnabled)
            {
                _tickerWindow.Show();
            }

            // Re-apply the saved live wallpaper (or playlist), so it survives a reboot.
            var playlist = (liveSettings.Playlist ?? new List<string>())
                .Where(f => !string.IsNullOrWhiteSpace(f) && File.Exists(f))
                .ToList();
            if (liveSettings.PlaylistActive && playlist.Count > 0)
            {
                _wallpaperEngine.StartPlaylist(playlist, liveSettings.RotationMinutes, liveSettings.PerMonitorEnabled);
            }
            else if (liveSettings.Enabled
                && !string.IsNullOrWhiteSpace(liveSettings.FilePath)
                && File.Exists(liveSettings.FilePath))
            {
                var kind = MainViewModel.DetectKind(liveSettings.FilePath);
                if (kind != Models.WallpaperKind.None)
                {
                    _wallpaperEngine.Start(liveSettings.FilePath, kind);
                }
            }

            _lifeModeService.Start();
            _tickerService.Start();
            _screensaverService.Start();
            if (settings.DynamicTransparencyEnabled)
            {
                _dynamicTaskbarService.Start();
            }

            if (settings.WidgetsEnabled)
            {
                _widgetsWindow.Show();
            }

            _mainWindow.Show();
        }
        catch (Exception ex)
        {
            CrashLog.Log(ex, "OnStartup");
            System.Windows.MessageBox.Show(
                $"Zooyie could not start:\n{ex.GetType().Name}: {ex.Message}\n\nThe full error was saved to crash.log next to Zooyie.exe.",
                "Zooyie", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Removing the playback window reveals the static wallpaper again.
        _wallpaperEngine?.Stop();
        _tray?.Dispose();
        _lifeModeService?.Stop();
        _tickerService?.Stop();
        _dynamicTaskbarService?.Stop();
        _screensaverService?.Stop();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Real quit: lets the main window close instead of hiding to tray.</summary>
    internal void Quit()
    {
        IsQuitting = true;
        Shutdown();
    }
}

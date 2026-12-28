using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using Microsoft.Win32;
using Zooyie.Models;
using Zooyie.Services;

namespace Zooyie.ViewModels;

/// <summary>
/// View-model for the one Zooyie control centre (MainWindow).
/// Sections: Visual themes + look, Live Wallpaper, Window Modifier,
/// Companion (Floating Zoya + Ticker + Auto Life Mode), Mods shelf.
/// It owns no windows itself: showing/hiding the floating companion, the
/// ticker and the widgets is done through events that App subscribes to,
/// and the live-wallpaper file dialog is requested through an event the
/// window handles. No MCA timer, no trading alerts — the user never asked for them.
///
/// Gap features (E1–E10) live here as plain properties/commands over the
/// services: dynamic transparency, desktop icons, theme import/export,
/// playlist + auto-pause + sound + screensaver, backdrop/corners/snap,
/// per-mode opacity, widgets, minimise-to-tray, restore-all, suggested mods.
/// </summary>
public class MainViewModel : INotifyPropertyChanged
{
    private readonly ZooyieSettings _settings;
    private readonly LiveWallpaperSettings _liveSettings;
    private readonly ThemeEngine _themeEngine;
    private readonly LifeModeService _lifeModeService;
    private readonly TickerService _tickerService;
    private readonly WallpaperEngine _wallpaperEngine;
    private readonly DynamicTaskbarService _dynamicTaskbarService;
    private readonly ScreensaverService _screensaverService;

    private ThemeProfile _selectedTheme;
    private string _accentColorHex;
    private int _transparencyLevel;
    private string _statusMessage = "Ready.";
    private string _currentLifeModeTickerText = string.Empty;

    // Live wallpaper state.
    private string _liveFilePath = string.Empty;
    private string _liveWallpaperStatus = "No live wallpaper running.";
    private bool _liveRunAtStartup;
    private string? _selectedPlaylistFile;

    // Window modifier state.
    private WindowInfo? _selectedWindow;
    private int _windowOpacity = 100;
    private bool _windowAlwaysOnTop;
    private bool _loadingWindowState;
    private string _selectedBackdrop = "None";
    private string _selectedCorner = "Default";

    public event PropertyChangedEventHandler? PropertyChanged;

    // Window visibility requests (App subscribes to these).
    public event Action? RequestShowFloatingZoya;
    public event Action? RequestHideFloatingZoya;
    public event Action? RequestShowTicker;
    public event Action? RequestHideTicker;
    public event Action? RequestShowWidgets;
    public event Action? RequestHideWidgets;
    public event Action? RequestShowMainWindow;

    /// <summary>Raised when the user picks "Choose file...": the window shows the file dialog and calls back with the path (or null).</summary>
    public event Action<Action<string?>>? RequestChooseLiveWallpaperFile;

    public MainViewModel(
        ZooyieSettings settings,
        LiveWallpaperSettings liveSettings,
        ThemeEngine themeEngine,
        LifeModeService lifeModeService,
        TickerService tickerService,
        WallpaperEngine wallpaperEngine,
        DynamicTaskbarService dynamicTaskbarService,
        ScreensaverService screensaverService)
    {
        _settings = settings;
        _liveSettings = liveSettings;
        _themeEngine = themeEngine;
        _lifeModeService = lifeModeService;
        _tickerService = tickerService;
        _wallpaperEngine = wallpaperEngine;
        _dynamicTaskbarService = dynamicTaskbarService;
        _screensaverService = screensaverService;

        Themes = new ObservableCollection<ThemeProfile>(_themeEngine.AllThemes);
        _selectedTheme = _themeEngine.CurrentTheme;
        _accentColorHex = string.IsNullOrEmpty(settings.AccentColorHex)
            ? _selectedTheme.AccentColorHex
            : settings.AccentColorHex;
        _transparencyLevel = settings.TransparencyLevel >= 0
            ? settings.TransparencyLevel
            : _selectedTheme.TransparencyLevel;

        _liveFilePath = liveSettings.FilePath ?? string.Empty;
        _liveRunAtStartup = liveSettings.RunAtStartup;

        // E4 + E8 switches on the engine, from the saved settings.
        _wallpaperEngine.AutoPauseFullscreen = liveSettings.AutoPauseFullscreen;
        _wallpaperEngine.AutoPauseOnBattery = liveSettings.AutoPauseOnBattery;
        _wallpaperEngine.AutoPauseInRdp = liveSettings.AutoPauseInRdp;
        _wallpaperEngine.SetSoundEnabled(liveSettings.SoundEnabled);

        Playlist = new ObservableCollection<string>(liveSettings.Playlist ?? new List<string>());

        Windows = new ObservableCollection<WindowInfo>();
        Mods = new ObservableCollection<ModInfo>(ModCatalog.Load());
        SuggestedMods = new ObservableCollection<SuggestedMod>(SuggestedModCatalog.All);
        LifeModes = new ObservableCollection<LifeMode>(settings.LifeModes);
        foreach (var mode in LifeModes)
        {
            mode.PropertyChanged += OnLifeModeChanged;
        }

        _lifeModeService.ModeChanged += mode =>
        {
            OnPropertyChanged(nameof(CurrentLifeMode));
            CurrentLifeModeTickerText = mode.TickerText;
            StatusMessage = $"Life mode switched to {mode.Name}.";
        };
        CurrentLifeModeTickerText = _lifeModeService.CurrentMode?.TickerText ?? string.Empty;

        _tickerService.LineChanged += _ => OnPropertyChanged(nameof(TickerCurrentLine));

        _wallpaperEngine.StatusChanged += message => LiveWallpaperStatus = message;
        _wallpaperEngine.PlayingChanged += _ =>
        {
            OnPropertyChanged(nameof(IsLiveWallpaperActive));
            OnPropertyChanged(nameof(IsLiveWallpaperPaused));
            OnPropertyChanged(nameof(LivePauseButtonText));
        };

        ApplyThemeCommand = new RelayCommand(p => ApplyTheme(p as ThemeProfile ?? SelectedTheme));
        ApplyAccentCommand = new RelayCommand(_ => ApplyAccent());
        ClearAccentOverrideCommand = new RelayCommand(_ => ClearAccentOverride());
        ApplyTransparencyCommand = new RelayCommand(_ => ApplyTransparency());
        BrowseWallpaperCommand = new RelayCommand(_ => BrowseWallpaper());
        RestoreDefaultTaskbarCommand = new RelayCommand(_ => RestoreDefaultTaskbar());
        ToggleFloatingZoyaCommand = new RelayCommand(_ => ToggleFloatingZoya());
        ToggleTickerCommand = new RelayCommand(_ => ToggleTicker());
        ToggleAutoLifeModeCommand = new RelayCommand(_ => ToggleAutoLifeMode());
        SetLifeModeCommand = new RelayCommand(p => SetLifeMode(p as string));
        RefreshTickerCommand = new RelayCommand(_ => RefreshTicker());
        OpenControlCentreCommand = new RelayCommand(_ => RequestShowMainWindow?.Invoke());
        QuitCommand = new RelayCommand(_ => ((App)System.Windows.Application.Current).Quit());

        PrevThemeCommand = new RelayCommand(_ => StepTheme(-1));
        NextThemeCommand = new RelayCommand(_ => StepTheme(1));
        PeekDesktopCommand = new RelayCommand(_ => PeekDesktop());
        ExportThemeCommand = new RelayCommand(_ => ExportTheme());
        ImportThemeCommand = new RelayCommand(_ => ImportTheme());
        OpenThemesFolderCommand = new RelayCommand(_ => OpenThemesFolder());
        RestoreAllCommand = new RelayCommand(_ => RestoreAll());

        ChooseLiveWallpaperFileCommand = new RelayCommand(_ => RequestChooseLiveWallpaperFile?.Invoke(OnLiveFileChosen));
        SetLiveWallpaperCommand = new RelayCommand(
            _ => SetLiveWallpaper(),
            _ => !string.IsNullOrWhiteSpace(LiveFilePath) && WallpaperEngine.DetectKind(LiveFilePath) != WallpaperKind.None);
        StopLiveWallpaperCommand = new RelayCommand(
            _ => StopLiveWallpaper(),
            _ => _wallpaperEngine.IsActive);
        ToggleLivePauseCommand = new RelayCommand(
            _ => ToggleLivePause(),
            _ => _wallpaperEngine.IsActive);

        AddPlaylistFilesCommand = new RelayCommand(_ => AddPlaylistFiles());
        RemovePlaylistFileCommand = new RelayCommand(
            _ => RemovePlaylistFile(),
            _ => SelectedPlaylistFile != null);
        NextPlaylistCommand = new RelayCommand(
            _ => NextPlaylist(),
            _ => _wallpaperEngine.IsActive && Playlist.Count > 0);
        StartPlaylistCommand = new RelayCommand(
            _ => StartPlaylist(),
            _ => Playlist.Count > 0);
        PreviewScreensaverCommand = new RelayCommand(
            _ => PreviewScreensaver(),
            _ => _wallpaperEngine.IsActive);

        RefreshWindowsCommand = new RelayCommand(_ => RefreshWindows());
        RestoreWindowCommand = new RelayCommand(
            _ => RestoreWindow(),
            _ => SelectedWindow != null);
        SnapWindowCommand = new RelayCommand(p => SnapWindow(p as string));
        ExportModCommand = new RelayCommand(p => ExportMod(p as ModInfo));
    }

    public ObservableCollection<ThemeProfile> Themes { get; }

    public ObservableCollection<WindowInfo> Windows { get; }

    public ObservableCollection<ModInfo> Mods { get; }

    /// <summary>H1–H6, surfaced on the Mods page (install guidance, no hooks).</summary>
    public ObservableCollection<SuggestedMod> SuggestedMods { get; }

    /// <summary>The Auto Life Mode profiles, with their per-mode opacity sliders (E10).</summary>
    public ObservableCollection<LifeMode> LifeModes { get; }

    public ThemeProfile SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (SetField(ref _selectedTheme, value))
            {
                OnPropertyChanged(nameof(ThemePositionText));
                OnPropertyChanged(nameof(ThemeDotsText));
                OnPropertyChanged(nameof(PreviewTaskbarOpacity));
            }
        }
    }

    /// <summary>"2 of 6" for the one-theme-at-a-time Visual tab.</summary>
    public string ThemePositionText
    {
        get
        {
            int index = Themes.IndexOf(SelectedTheme);
            return index < 0 ? string.Empty : $"{index + 1} of {Themes.Count}";
        }
    }

    /// <summary>● ○ ○ ○ ○ ○ — one dot per theme, filled for the current one.</summary>
    public string ThemeDotsText
    {
        get
        {
            int index = Themes.IndexOf(SelectedTheme);
            if (index < 0 || Themes.Count == 0)
            {
                return string.Empty;
            }

            return string.Concat(Enumerable.Range(0, Themes.Count).Select(i => i == index ? "● " : "○ ")).TrimEnd();
        }
    }

    /// <summary>0-1, for the taskbar preview bar on the Visual tab.</summary>
    public double PreviewTaskbarOpacity => Math.Clamp(TransparencyLevel, 0, 100) / 100.0;

    public string AccentColorHex
    {
        get => _accentColorHex;
        set => SetField(ref _accentColorHex, value);
    }

    public int TransparencyLevel
    {
        get => _transparencyLevel;
        set
        {
            if (SetField(ref _transparencyLevel, value))
            {
                OnPropertyChanged(nameof(PreviewTaskbarOpacity));
            }
        }
    }

    public string TaskbarAlignment
    {
        get => _settings.TaskbarAlignment;
        set
        {
            _settings.TaskbarAlignment = value;
            SettingsStore.Save(_settings);
            WindowsLook.SetTaskbarAlignment(value);
            OnPropertyChanged();
            StatusMessage = $"Taskbar buttons moved to the {value}.";
        }
    }

    public bool TickerEnabled
    {
        get => _settings.TickerEnabled;
        set
        {
            _settings.TickerEnabled = value;
            SettingsStore.Save(_settings);
            OnPropertyChanged();
            if (value) RequestShowTicker?.Invoke(); else RequestHideTicker?.Invoke();
        }
    }

    public bool FloatingZoyaEnabled
    {
        get => _settings.FloatingZoyaEnabled;
        set
        {
            _settings.FloatingZoyaEnabled = value;
            SettingsStore.Save(_settings);
            OnPropertyChanged();
            if (value) RequestShowFloatingZoya?.Invoke(); else RequestHideFloatingZoya?.Invoke();
        }
    }

    public bool AutoLifeModeEnabled
    {
        get => _settings.AutoLifeModeEnabled;
        set
        {
            _settings.AutoLifeModeEnabled = value;
            SettingsStore.Save(_settings);
            OnPropertyChanged();
        }
    }

    /// <summary>E5 — desktop widgets overlay on/off.</summary>
    public bool WidgetsEnabled
    {
        get => _settings.WidgetsEnabled;
        set
        {
            _settings.WidgetsEnabled = value;
            SettingsStore.Save(_settings);
            OnPropertyChanged();
            if (value) RequestShowWidgets?.Invoke(); else RequestHideWidgets?.Invoke();
        }
    }

    /// <summary>E6 — minimising the control centre hides it to the tray instead of the taskbar.</summary>
    public bool MinimizeToTray
    {
        get => _settings.MinimizeToTray;
        set
        {
            _settings.MinimizeToTray = value;
            SettingsStore.Save(_settings);
            OnPropertyChanged();
        }
    }

    /// <summary>E1 — dynamic taskbar transparency on/off.</summary>
    public bool DynamicTransparencyEnabled
    {
        get => _settings.DynamicTransparencyEnabled;
        set
        {
            _settings.DynamicTransparencyEnabled = value;
            SettingsStore.Save(_settings);
            OnPropertyChanged();
            if (value)
            {
                _dynamicTaskbarService.Start();
                StatusMessage = "Dynamic transparency is on — opaque over maximised windows, clear on the desktop.";
            }
            else
            {
                _dynamicTaskbarService.Stop();
                _dynamicTaskbarService.Refresh();
                StatusMessage = "Dynamic transparency is off — back to the saved theme.";
            }
        }
    }

    /// <summary>E9 — desktop icons hidden on/off.</summary>
    public bool DesktopIconsHidden
    {
        get => _settings.DesktopIconsHidden;
        set
        {
            _settings.DesktopIconsHidden = value;
            SettingsStore.Save(_settings);
            OnPropertyChanged();
            if (!DesktopIconService.SetIconsHidden(value))
            {
                StatusMessage = "Could not change the desktop icons.";
            }
            else
            {
                StatusMessage = value ? "Desktop icons hidden." : "Desktop icons shown.";
            }
        }
    }

    public string CurrentLifeMode => _lifeModeService.CurrentModeName;

    public string CurrentLifeModeTickerText
    {
        get => _currentLifeModeTickerText;
        set => SetField(ref _currentLifeModeTickerText, value);
    }

    public string TickerCurrentLine => _tickerService.CurrentLine;

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetField(ref _statusMessage, value);
    }

    // ---- Live Wallpaper ----

    public string LiveFilePath
    {
        get => _liveFilePath;
        private set
        {
            if (_liveFilePath != value)
            {
                _liveFilePath = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LiveKindLabel));
            }
        }
    }

    public string LiveKindLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(LiveFilePath))
            {
                return "No file chosen yet.";
            }

            return WallpaperEngine.DetectKind(LiveFilePath) switch
            {
                WallpaperKind.Video => "Type: Video (MP4 / WebM) — best quality.",
                WallpaperKind.Gif => "Type: Animated GIF — 256 colours only, see the note below.",
                _ => "Type: unsupported file. Pick an .mp4, .webm or .gif file."
            };
        }
    }

    public string LiveWallpaperStatus
    {
        get => _liveWallpaperStatus;
        private set => SetField(ref _liveWallpaperStatus, value);
    }

    public bool IsLiveWallpaperActive => _wallpaperEngine.IsActive;

    public bool IsLiveWallpaperPaused => _wallpaperEngine.IsPaused;

    public string LivePauseButtonText => IsLiveWallpaperPaused ? "Resume" : "Pause";

    public bool LiveRunAtStartup
    {
        get => _liveRunAtStartup;
        set
        {
            if (_liveRunAtStartup != value)
            {
                _liveRunAtStartup = value;
                OnPropertyChanged();
                _liveSettings.RunAtStartup = value;
                StartupService.SetEnabled(value);
                LiveWallpaperSettingsStore.Save(_liveSettings);
            }
        }
    }

    /// <summary>E8 — video wallpaper sound on/off.</summary>
    public bool WallpaperSoundEnabled
    {
        get => _liveSettings.SoundEnabled;
        set
        {
            _liveSettings.SoundEnabled = value;
            LiveWallpaperSettingsStore.Save(_liveSettings);
            _wallpaperEngine.SetSoundEnabled(value);
            OnPropertyChanged();
            StatusMessage = value ? "Wallpaper sound on." : "Wallpaper sound off (muted).";
        }
    }

    /// <summary>E4 — pause on fullscreen game/app.</summary>
    public bool AutoPauseFullscreen
    {
        get => _liveSettings.AutoPauseFullscreen;
        set
        {
            _liveSettings.AutoPauseFullscreen = value;
            LiveWallpaperSettingsStore.Save(_liveSettings);
            _wallpaperEngine.AutoPauseFullscreen = value;
            OnPropertyChanged();
        }
    }

    /// <summary>E4 — pause on battery.</summary>
    public bool AutoPauseOnBattery
    {
        get => _liveSettings.AutoPauseOnBattery;
        set
        {
            _liveSettings.AutoPauseOnBattery = value;
            LiveWallpaperSettingsStore.Save(_liveSettings);
            _wallpaperEngine.AutoPauseOnBattery = value;
            OnPropertyChanged();
        }
    }

    /// <summary>E4 — pause in a remote session.</summary>
    public bool AutoPauseInRdp
    {
        get => _liveSettings.AutoPauseInRdp;
        set
        {
            _liveSettings.AutoPauseInRdp = value;
            LiveWallpaperSettingsStore.Save(_liveSettings);
            _wallpaperEngine.AutoPauseInRdp = value;
            OnPropertyChanged();
        }
    }

    // ---- E3: playlist ----

    public ObservableCollection<string> Playlist { get; }

    public string? SelectedPlaylistFile
    {
        get => _selectedPlaylistFile;
        set => SetField(ref _selectedPlaylistFile, value);
    }

    /// <summary>Minutes between playlist rotations. 1-1440.</summary>
    public int RotationMinutes
    {
        get => _liveSettings.RotationMinutes;
        set
        {
            int clamped = Math.Clamp(value, 1, 1440);
            if (_liveSettings.RotationMinutes != clamped)
            {
                _liveSettings.RotationMinutes = clamped;
                LiveWallpaperSettingsStore.Save(_liveSettings);
                OnPropertyChanged();
            }
        }
    }

    /// <summary>One wallpaper window per monitor.</summary>
    public bool PerMonitorEnabled
    {
        get => _liveSettings.PerMonitorEnabled;
        set
        {
            _liveSettings.PerMonitorEnabled = value;
            LiveWallpaperSettingsStore.Save(_liveSettings);
            OnPropertyChanged();
        }
    }

    // ---- E8: screensaver ----

    public bool ScreensaverEnabled
    {
        get => _liveSettings.ScreensaverEnabled;
        set
        {
            _liveSettings.ScreensaverEnabled = value;
            LiveWallpaperSettingsStore.Save(_liveSettings);
            OnPropertyChanged();
            StatusMessage = value
                ? $"Screensaver on — the live wallpaper shows full-screen after {ScreensaverIdleMinutes} idle minutes."
                : "Screensaver off.";
        }
    }

    /// <summary>Idle minutes before the screensaver shows. 1-120.</summary>
    public int ScreensaverIdleMinutes
    {
        get => _liveSettings.ScreensaverIdleMinutes;
        set
        {
            int clamped = Math.Clamp(value, 1, 120);
            if (_liveSettings.ScreensaverIdleMinutes != clamped)
            {
                _liveSettings.ScreensaverIdleMinutes = clamped;
                LiveWallpaperSettingsStore.Save(_liveSettings);
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Decides video vs GIF from the file extension.</summary>
    public static WallpaperKind DetectKind(string? path)
    {
        return WallpaperEngine.DetectKind(path);
    }

    /// <summary>Used by the tray menu: pause when playing, resume when paused.</summary>
    public void ToggleLivePauseFromTray()
    {
        if (_wallpaperEngine.IsActive)
        {
            ToggleLivePause();
        }
    }

    /// <summary>Used by the tray menu.</summary>
    public void StopLiveWallpaperFromTray()
    {
        if (_wallpaperEngine.IsActive)
        {
            StopLiveWallpaper();
        }
    }

    // ---- Window Modifier ----

    public WindowInfo? SelectedWindow
    {
        get => _selectedWindow;
        set
        {
            if (_selectedWindow == value)
            {
                return;
            }

            _selectedWindow = value;
            OnPropertyChanged();

            // Read the window's current state into the controls.
            _loadingWindowState = true;
            if (value != null)
            {
                var state = WindowModifierService.GetState(value.Hwnd);
                _windowOpacity = state.Opacity;
                _windowAlwaysOnTop = state.Topmost;
            }
            else
            {
                _windowOpacity = 100;
                _windowAlwaysOnTop = false;
            }

            _loadingWindowState = false;
            OnPropertyChanged(nameof(WindowOpacity));
            OnPropertyChanged(nameof(WindowAlwaysOnTop));
        }
    }

    /// <summary>0-100. Applies live to the selected window while dragging.</summary>
    public int WindowOpacity
    {
        get => _windowOpacity;
        set
        {
            int clamped = Math.Clamp(value, 30, 100);
            if (_windowOpacity == clamped)
            {
                return;
            }

            _windowOpacity = clamped;
            OnPropertyChanged();
            if (_loadingWindowState || SelectedWindow == null)
            {
                return;
            }

            if (!WindowModifierService.TrySetOpacity(SelectedWindow.Hwnd, clamped, out string error))
            {
                StatusMessage = $"Could not change '{SelectedWindow.Title}': {error}";
            }
        }
    }

    /// <summary>Applies immediately to the selected window when toggled.</summary>
    public bool WindowAlwaysOnTop
    {
        get => _windowAlwaysOnTop;
        set
        {
            if (_windowAlwaysOnTop == value)
            {
                return;
            }

            _windowAlwaysOnTop = value;
            OnPropertyChanged();
            if (_loadingWindowState || SelectedWindow == null)
            {
                return;
            }

            if (!WindowModifierService.TrySetTopmost(SelectedWindow.Hwnd, value, out string error))
            {
                StatusMessage = $"Could not change '{SelectedWindow.Title}': {error}";
            }
            else
            {
                StatusMessage = value
                    ? $"'{SelectedWindow.Title}' is now always on top."
                    : $"'{SelectedWindow.Title}' is back to normal.";
            }
        }
    }

    /// <summary>E2 — DWM backdrop options for the selected window.</summary>
    public string[] BackdropOptions { get; } = { "None", "Mica", "Acrylic", "Tabbed" };

    public string SelectedBackdrop
    {
        get => _selectedBackdrop;
        set
        {
            if (_selectedBackdrop == value)
            {
                return;
            }

            _selectedBackdrop = value;
            OnPropertyChanged();
            if (_loadingWindowState || SelectedWindow == null)
            {
                return;
            }

            if (!WindowModifierService.TrySetBackdrop(SelectedWindow.Hwnd, value, out string error))
            {
                StatusMessage = $"Could not change '{SelectedWindow.Title}': {error}";
            }
            else
            {
                StatusMessage = $"'{SelectedWindow.Title}' backdrop: {value}.";
            }
        }
    }

    /// <summary>E2 — corner style options for the selected window.</summary>
    public string[] CornerOptions { get; } = { "Default", "Square", "Round", "Small round" };

    public string SelectedCorner
    {
        get => _selectedCorner;
        set
        {
            if (_selectedCorner == value)
            {
                return;
            }

            _selectedCorner = value;
            OnPropertyChanged();
            if (_loadingWindowState || SelectedWindow == null)
            {
                return;
            }

            if (!WindowModifierService.TrySetCornerPreference(SelectedWindow.Hwnd, value, out string error))
            {
                StatusMessage = $"Could not change '{SelectedWindow.Title}': {error}";
            }
            else
            {
                StatusMessage = $"'{SelectedWindow.Title}' corners: {value}.";
            }
        }
    }

    // ---- Commands ----

    public RelayCommand ApplyThemeCommand { get; }
    public RelayCommand ApplyAccentCommand { get; }
    public RelayCommand ClearAccentOverrideCommand { get; }
    public RelayCommand ApplyTransparencyCommand { get; }
    public RelayCommand BrowseWallpaperCommand { get; }
    public RelayCommand RestoreDefaultTaskbarCommand { get; }
    public RelayCommand ToggleFloatingZoyaCommand { get; }
    public RelayCommand ToggleTickerCommand { get; }
    public RelayCommand ToggleAutoLifeModeCommand { get; }
    public RelayCommand SetLifeModeCommand { get; }
    public RelayCommand RefreshTickerCommand { get; }
    public RelayCommand OpenControlCentreCommand { get; }
    public RelayCommand QuitCommand { get; }
    public RelayCommand PrevThemeCommand { get; }
    public RelayCommand NextThemeCommand { get; }
    public RelayCommand PeekDesktopCommand { get; }
    public RelayCommand ExportThemeCommand { get; }
    public RelayCommand ImportThemeCommand { get; }
    public RelayCommand OpenThemesFolderCommand { get; }
    public RelayCommand RestoreAllCommand { get; }
    public RelayCommand ChooseLiveWallpaperFileCommand { get; }
    public RelayCommand SetLiveWallpaperCommand { get; }
    public RelayCommand StopLiveWallpaperCommand { get; }
    public RelayCommand ToggleLivePauseCommand { get; }
    public RelayCommand AddPlaylistFilesCommand { get; }
    public RelayCommand RemovePlaylistFileCommand { get; }
    public RelayCommand NextPlaylistCommand { get; }
    public RelayCommand StartPlaylistCommand { get; }
    public RelayCommand PreviewScreensaverCommand { get; }
    public RelayCommand RefreshWindowsCommand { get; }
    public RelayCommand RestoreWindowCommand { get; }
    public RelayCommand SnapWindowCommand { get; }
    public RelayCommand ExportModCommand { get; }

    private void ApplyTheme(ThemeProfile theme)
    {
        try
        {
            _themeEngine.Apply(theme);
            SelectedTheme = theme;
            AccentColorHex = string.IsNullOrEmpty(_settings.AccentColorHex) ? theme.AccentColorHex : _settings.AccentColorHex;
            TransparencyLevel = _settings.TransparencyLevel >= 0 ? _settings.TransparencyLevel : theme.TransparencyLevel;
            StatusMessage = $"Theme '{theme.Name}' applied.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not apply theme: {ex.Message}";
        }
    }

    private void StepTheme(int step)
    {
        if (Themes.Count == 0)
        {
            return;
        }

        int index = Themes.IndexOf(SelectedTheme);
        if (index < 0)
        {
            index = 0;
        }

        index = (index + step + Themes.Count) % Themes.Count;
        SelectedTheme = Themes[index];
    }

    private void ApplyAccent()
    {
        var hex = (AccentColorHex ?? string.Empty).Trim();
        if (!IsValidHex(hex))
        {
            StatusMessage = "Accent must be #RRGGBB, e.g. #C4B5FD.";
            return;
        }

        try
        {
            _themeEngine.ApplyAccent(hex);
            StatusMessage = $"Accent {hex} applied.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not set accent: {ex.Message}";
        }
    }

    private void ClearAccentOverride()
    {
        _themeEngine.ClearAccentOverride();
        AccentColorHex = _themeEngine.CurrentTheme.AccentColorHex;
        StatusMessage = "Accent override cleared; using the theme's accent.";
    }

    private void ApplyTransparency()
    {
        _settings.TransparencyLevel = Math.Clamp(TransparencyLevel, 0, 100);
        SettingsStore.Save(_settings);
        _themeEngine.Apply(_themeEngine.CurrentTheme);
        StatusMessage = $"Transparency set to {TransparencyLevel}%.";
    }

    private void BrowseWallpaper()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Pick a wallpaper for this theme",
            Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp|All files|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            SelectedTheme.WallpaperPath = dialog.FileName;
            _themeEngine.Apply(SelectedTheme);
            StatusMessage = $"Wallpaper set for '{SelectedTheme.Name}'.";
        }
    }

    private void RestoreDefaultTaskbar()
    {
        _themeEngine.RestoreDefaultTaskbar();
        StatusMessage = "Taskbar restored to the Windows default.";
    }

    /// <summary>E9 — Peek: shows the desktop (minimises everything).</summary>
    private void PeekDesktop()
    {
        StatusMessage = DesktopIconService.PeekDesktop()
            ? "Peeked at the desktop."
            : "Could not peek at the desktop.";
    }

    /// <summary>E7 — saves the selected theme as a shareable JSON file.</summary>
    private void ExportTheme()
    {
        var path = ThemeEngine.SaveCustomTheme(SelectedTheme);
        StatusMessage = path != null
            ? $"Theme '{SelectedTheme.Name}' exported to {path}."
            : $"Could not export theme '{SelectedTheme.Name}'.";
    }

    /// <summary>E7 — imports a theme JSON file into the themes folder.</summary>
    private void ImportTheme()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import a Zooyie theme",
            Filter = "Zooyie theme (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var theme = ThemeEngine.ImportThemeFile(dialog.FileName);
        if (theme == null)
        {
            StatusMessage = "That file is not a Zooyie theme.";
            return;
        }

        RefreshThemes();
        SelectedTheme = Themes.FirstOrDefault(t => t.Name == theme.Name) ?? theme;
        StatusMessage = $"Theme '{theme.Name}' imported.";
    }

    /// <summary>E7 — opens %AppData%\Zooyie\themes in Explorer.</summary>
    private void OpenThemesFolder()
    {
        try
        {
            Directory.CreateDirectory(ThemeEngine.CustomThemesFolder);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + ThemeEngine.CustomThemesFolder + "\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Could not open the themes folder: {ex.Message}";
        }
    }

    private void RefreshThemes()
    {
        var selected = SelectedTheme?.Name;
        Themes.Clear();
        foreach (var theme in _themeEngine.AllThemes)
        {
            Themes.Add(theme);
        }

        SelectedTheme = Themes.FirstOrDefault(t => t.Name == selected) ?? Themes.FirstOrDefault() ?? _themeEngine.CurrentTheme;
    }

    /// <summary>
    /// E10 — "Restore all" safety net: stops the live wallpaper and restores
    /// the static wallpaper, clears the accent override, restores the default
    /// taskbar, and restores every window Zooyie changed.
    /// </summary>
    private void RestoreAll()
    {
        _wallpaperEngine.Stop();
        _liveSettings.Enabled = false;
        _liveSettings.PlaylistActive = false;
        LiveWallpaperSettingsStore.Save(_liveSettings);
        WallpaperEngine.RestoreStaticWallpaper(_liveSettings.OriginalWallpaperPath);

        _themeEngine.ClearAccentOverride();
        AccentColorHex = _themeEngine.CurrentTheme.AccentColorHex;
        _themeEngine.RestoreDefaultTaskbar();

        int restored = WindowModifierService.RestoreAllWindows();
        OnPropertyChanged(nameof(IsLiveWallpaperActive));
        OnPropertyChanged(nameof(IsLiveWallpaperPaused));
        OnPropertyChanged(nameof(LivePauseButtonText));
        StatusMessage = $"Restored all: {restored} window(s), taskbar and accent back to default, live wallpaper stopped.";
    }

    private void ToggleFloatingZoya()
    {
        FloatingZoyaEnabled = !FloatingZoyaEnabled;
    }

    private void ToggleTicker()
    {
        TickerEnabled = !TickerEnabled;
    }

    private void ToggleAutoLifeMode()
    {
        AutoLifeModeEnabled = !AutoLifeModeEnabled;
        if (AutoLifeModeEnabled)
        {
            _lifeModeService.ClearManualMode();
        }

        StatusMessage = AutoLifeModeEnabled ? "Auto Life Mode is on." : "Auto Life Mode is off.";
    }

    private void SetLifeMode(string? modeName)
    {
        if (string.IsNullOrEmpty(modeName))
        {
            _lifeModeService.ClearManualMode();
            StatusMessage = "Life mode is automatic again.";
            return;
        }

        _lifeModeService.SetManualMode(modeName);
        StatusMessage = $"Life mode set to {modeName} (manual).";
    }

    private void OnLifeModeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(LifeMode.TransparencyLevel))
        {
            return;
        }

        // E10: a mode's opacity slider moved — save it and apply it now
        // if that mode is the active one.
        SettingsStore.Save(_settings);
        _lifeModeService.ReapplyCurrentMode();
    }

    private void RefreshTicker()
    {
        _tickerService.Reload();
        OnPropertyChanged(nameof(TickerCurrentLine));
        StatusMessage = "Ticker feed reloaded.";
    }

    private void OnLiveFileChosen(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        LiveFilePath = path;
        var kind = WallpaperEngine.DetectKind(path);
        _liveSettings.FilePath = path;
        _liveSettings.Kind = kind;
        LiveWallpaperSettingsStore.Save(_liveSettings);

        LiveWallpaperStatus = kind == WallpaperKind.None
            ? "That file type is not supported. Pick an .mp4, .webm or .gif file."
            : "Picked: " + Path.GetFileName(path) + ". Press 'Set as live wallpaper'.";
    }

    private void SetLiveWallpaper()
    {
        if (string.IsNullOrWhiteSpace(LiveFilePath))
        {
            LiveWallpaperStatus = "Pick a video or GIF file first.";
            return;
        }

        var kind = WallpaperEngine.DetectKind(LiveFilePath);
        if (kind == WallpaperKind.None)
        {
            LiveWallpaperStatus = "That file type is not supported. Pick an .mp4, .webm or .gif file.";
            return;
        }

        // Remember the static wallpaper once, so "Stop / restore" can put it back.
        if (string.IsNullOrWhiteSpace(_liveSettings.OriginalWallpaperPath))
        {
            _liveSettings.OriginalWallpaperPath = WallpaperEngine.GetCurrentStaticWallpaperPath();
        }

        if (_wallpaperEngine.Start(LiveFilePath, kind))
        {
            _liveSettings.FilePath = LiveFilePath;
            _liveSettings.Kind = kind;
            _liveSettings.Enabled = true;
            _liveSettings.PlaylistActive = false;
            LiveWallpaperSettingsStore.Save(_liveSettings);
        }
    }

    private void StopLiveWallpaper()
    {
        _wallpaperEngine.Stop();
        _liveSettings.Enabled = false;
        _liveSettings.PlaylistActive = false;
        LiveWallpaperSettingsStore.Save(_liveSettings);
        WallpaperEngine.RestoreStaticWallpaper(_liveSettings.OriginalWallpaperPath);
        LiveWallpaperStatus = "Live wallpaper stopped. Original wallpaper restored.";
        OnPropertyChanged(nameof(IsLiveWallpaperActive));
        OnPropertyChanged(nameof(IsLiveWallpaperPaused));
        OnPropertyChanged(nameof(LivePauseButtonText));
    }

    private void ToggleLivePause()
    {
        if (_wallpaperEngine.IsPaused)
        {
            _wallpaperEngine.Resume();
        }
        else
        {
            _wallpaperEngine.Pause();
        }

        OnPropertyChanged(nameof(IsLiveWallpaperPaused));
        OnPropertyChanged(nameof(LivePauseButtonText));
    }

    // ---- E3: playlist ----

    private void SavePlaylist()
    {
        _liveSettings.Playlist = Playlist.ToList();
        LiveWallpaperSettingsStore.Save(_liveSettings);
    }

    private void AddPlaylistFiles()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Add files to the playlist",
            Filter = "Video files (*.mp4;*.webm)|*.mp4;*.webm|Animated GIF (*.gif)|*.gif|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = true
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        int added = 0;
        foreach (var file in dialog.FileNames)
        {
            if (WallpaperEngine.DetectKind(file) == WallpaperKind.None)
            {
                continue;
            }

            if (!Playlist.Contains(file))
            {
                Playlist.Add(file);
                added++;
            }
        }

        if (added > 0)
        {
            SavePlaylist();
        }

        StatusMessage = added > 0
            ? $"Added {added} file(s) to the playlist."
            : "No playable files added — pick .mp4, .webm or .gif files.";
    }

    private void RemovePlaylistFile()
    {
        if (SelectedPlaylistFile == null)
        {
            return;
        }

        Playlist.Remove(SelectedPlaylistFile);
        SelectedPlaylistFile = null;
        SavePlaylist();
        StatusMessage = "Removed from the playlist.";
    }

    private void NextPlaylist()
    {
        _wallpaperEngine.NextPlaylist();
    }

    private void StartPlaylist()
    {
        if (Playlist.Count == 0)
        {
            StatusMessage = "Add files to the playlist first.";
            return;
        }

        if (string.IsNullOrWhiteSpace(_liveSettings.OriginalWallpaperPath))
        {
            _liveSettings.OriginalWallpaperPath = WallpaperEngine.GetCurrentStaticWallpaperPath();
        }

        if (_wallpaperEngine.StartPlaylist(Playlist.ToList(), RotationMinutes, PerMonitorEnabled))
        {
            _liveSettings.Enabled = true;
            _liveSettings.PlaylistActive = true;
            SavePlaylist();
            LiveWallpaperSettingsStore.Save(_liveSettings);
        }
    }

    /// <summary>E8 — shows the screensaver once, for preview.</summary>
    private void PreviewScreensaver()
    {
        _screensaverService.Preview();
        StatusMessage = "Screensaver preview — click or press any key to close it.";
    }

    private void RefreshWindows()
    {
        var previous = SelectedWindow?.Hwnd;
        var windows = WindowModifierService.ListWindows();
        Windows.Clear();
        foreach (var window in windows)
        {
            Windows.Add(window);
        }

        SelectedWindow = previous.HasValue
            ? Windows.FirstOrDefault(w => w.Hwnd == previous.Value)
            : null;
        StatusMessage = $"Found {Windows.Count} windows.";
    }

    private void RestoreWindow()
    {
        if (SelectedWindow == null)
        {
            return;
        }

        if (WindowModifierService.TryRestore(SelectedWindow.Hwnd, out string error))
        {
            _loadingWindowState = true;
            _windowOpacity = 100;
            _windowAlwaysOnTop = false;
            _loadingWindowState = false;
            OnPropertyChanged(nameof(WindowOpacity));
            OnPropertyChanged(nameof(WindowAlwaysOnTop));
            StatusMessage = $"'{SelectedWindow.Title}' restored to normal.";
        }
        else
        {
            StatusMessage = $"Could not restore '{SelectedWindow.Title}': {error}";
        }
    }

    /// <summary>E6 — snap preset for the selected window.</summary>
    private void SnapWindow(string? preset)
    {
        if (SelectedWindow == null)
        {
            StatusMessage = "Pick a window from the list first.";
            return;
        }

        if (string.IsNullOrEmpty(preset))
        {
            return;
        }

        StatusMessage = WindowModifierService.TrySnap(SelectedWindow.Hwnd, preset, out string error)
            ? $"'{SelectedWindow.Title}' snapped: {preset}."
            : $"Could not snap '{SelectedWindow.Title}': {error}";
    }

    private void ExportMod(ModInfo? mod)
    {
        if (mod == null)
        {
            return;
        }

        var path = ModCatalog.Export(mod);
        StatusMessage = path != null
            ? $"Mod exported to {path}."
            : $"Could not export '{mod.Name}'.";
    }

    private static bool IsValidHex(string hex)
    {
        if (hex.Length != 7 || hex[0] != '#')
        {
            return false;
        }

        return hex.Skip(1).All(c => Uri.IsHexDigit(c));
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

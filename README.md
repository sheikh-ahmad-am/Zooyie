# Zooyie v1.0 — your own Windows customization app, in ONE exe

**Zooyie** is Md Ahmad's own Windows customization app, decided 26 Dec 2026:
everything in one place — visual themes, live wallpaper, a window modifier,
a floating Zoya companion, a live ticker, Auto Life Mode, and a mods shelf.

Logo: #3 pink / purple minimalist Z (`src/Zooyie/Assets/zooyie-logo.jpg`).

> **This is an original app.** It is built only from the user's own setup
> (his themes, his settings) and public Windows APIs (Win32, WPF, .NET).
> It does not copy, embed, or reproduce any other program's code.

---

## The design — dark minimalist (approved v4)

One accent, nothing heavy. Window background `#0E0C14` (near-black); panels
are transparent with 1px hairline borders `#262033` (no filled cards);
primary text `#EDEAF4`, secondary `#A79DB8`, muted `#7C738C`; a single
accent `#C4B5FD` (soft lilac), used sparingly — the active nav underline,
the one primary action, the selected item. Light type (FontWeight Light),
26px section titles, 10px uppercase labels, ~26px window padding.
Navigation is a plain text row (Visual · Live Wallpaper · Window Modifier ·
Companion · Mods), not chunky tabs. Actions are text links with a "→",
not filled buttons. The Z logo keeps its own pink/purple gradient image;
pink is not used anywhere else in the UI.

---

## What the one app does (5 sections, one window)

| Section | What it does |
|---|---|
| **Visual** | Six one-click themes, shown **one at a time** (big name, description, preview, ‹ › arrows + dots, "Apply this theme →"): **SimplyTransparent** (fully see-through taskbar), **TranslucentStartMenu** (acrylic), **TranslucentShell** (acrylic, deeper), **Translucent Explorer11** (light acrylic — this one was OFF in his setup, so it is marked as such), **Midnight Lilac** (dark acrylic, barely there), **Soft Frost** (light blur). Plus look controls: accent colour (#RRGGBB, with override), taskbar transparency slider (0–100%), taskbar buttons left/center, wallpaper per theme, restore Windows default taskbar. **Dynamic transparency** (E1): opaque over maximised windows / Start open, clear on the desktop. **Desktop icons** (E9): hide/show + Peek. **Themes** (E7): export the selected theme as a shareable `.zooyie-theme.json`, import a theme file, open the themes folder (`%AppData%\Zooyie\themes`). |
| **Live Wallpaper** | Pick a video (`.mp4`, `.webm`) or an animated GIF (`.gif`) and it plays as the desktop wallpaper — behind the desktop icons, across all monitors, on a loop. Pause/resume, stop/restore the original wallpaper, run at startup, **sound toggle** (E8, muted by default). **Playlist** (E3): add files, rotate every N minutes, per-monitor wallpaper (one window per monitor when there is more than one). **Auto-pause** (E4): pause on fullscreen game/app, on battery, in a remote session — resumes itself when the condition clears. **Screensaver** (E8): shows the live wallpaper full-screen after N idle minutes; any click or key closes it. |
| **Window Modifier** | Lists the running top-level windows (title + process). Pick one, then: transparency slider (live, 30–100%) and an always-on-top toggle. **Backdrop** (E2): Mica / Acrylic / Tabbed / None per window via DWM, plus **corner style** (square / round / small round). **Snap** (E6): left / right / maximise / centre presets. **Hotkey** (E6): **Ctrl+Alt+T** toggles always-on-top for the window in front, anywhere in Windows. Restore puts the window back to fully opaque, not on top, backdrop + corners back to default. Elevated (admin) windows refuse the change — the status bar says so plainly. |
| **Companion** | **Auto Life Mode**: Study 06:00–16:00, Chill 16:00–22:00, Sleep 22:00–06:00 — switches the accent colour (and wallpaper, if set) automatically, with manual override buttons. **Per-mode taskbar opacity** (E10): one slider per mode on this tab. **Floating Zoya**: small always-on-top Z logo, drag it anywhere, double-click opens the control centre, right-click menu, shows the current life mode under the logo. **Live Ticker**: thin bar at the top of the screen — time, date, current life-mode line, and a rotating line from `Data/ticker-feed.json`. **Desktop widgets** (E5): clock/date, weather (open-meteo, no key), CPU/RAM/network, ticker line, notes — borderless overlay, draggable, position remembered. **Minimise to tray** (E6): minimising the control centre hides it to the tray. **Restore all** (E10): one click stops the live wallpaper, restores the default taskbar, clears the accent override and restores every window Zooyie changed. |
| **Mods** | A shelf of 9 mods (see below). Zooyie does NOT run them — they run inside Windhawk. Install from Windhawk's Explore tab (search the name, then Install), or Export the file from here to your Downloads folder. Below the shelf, **8 suggested mods** (H1–H6): the hard features Zooyie cannot do itself, each naming the mod that provides it with "Install in Windhawk Explore" guidance. |

### The 9 mods on the shelf

From the official public mod collection, as data files only (`src/Zooyie/Data/Mods/*.wh.cpp`):

- Taskbar Dock Animation — animates taskbar icons on mouse hover like in macOS
- Better file sizes in Explorer details — folder sizes, human-readable MB/GB units
- Taskbar Clock Customization — custom date/time format, weather, performance metrics, media player info
- Taskbar auto-hide when maximized — taskbar hides only when a window is maximized
- Taskbar Labels for Windows 11 — customize text labels and combining for running programs
- Compact Start Menu — a compact, ungrouped All apps view
- Windows 11 Settings Styler — customize the Settings app with themes
- Vertical Taskbar for Windows 11 — move the taskbar to the left or right side
- Classic context menu on Windows 11 — always show the classic context menu

## How the look works (honest version)

Zooyie v1 uses **public Windows APIs only**:

- **Wallpaper** — `SystemParametersInfo(SPI_SETDESKWALLPAPER)`.
- **Accent colour** — the `HKCU\SOFTWARE\Microsoft\Windows\DWM` `AccentColor` value Windows itself reads, plus `ColorPrevalence`.
- **Transparency** — the `Themes\Personalize` `EnableTransparency` value.
- **Taskbar buttons left/center** — `Explorer\Advanced` `TaskbarAl`.
- **Taskbar backdrop** — `SetWindowCompositionAttribute` on `Shell_TrayWnd` (transparent / acrylic / blur), the same public technique transparency tools use.
- **Live wallpaper** — the public Progman/WorkerW technique: message `0x052C` to Progman spawns a WorkerW behind the icons; the playback window is re-parented to it.
- **Window modifier** — `SetLayeredWindowAttributes` (opacity) and `SetWindowPos` TOPMOST (always on top); `DwmSetWindowAttribute` for Mica/Acrylic/Tabbed backdrops and corner style; `MonitorFromWindow` + work area for snap presets.
- **Dynamic transparency** — a 1-second check of the foreground window (`GetForegroundWindow`, `IsZoomed`, Start-menu host process) re-applies the taskbar effect.
- **Desktop icons** — the shell's own setting (`SHGetSetSettings`, `fHideIcons`); Peek via `Shell.Application` `ToggleDesktop`.
- **Auto-pause** — fullscreen check (foreground rect vs monitor rect), battery (`GetSystemPowerStatus`), remote session (`GetSystemMetrics(SM_REMOTESESSION)`).
- **Screensaver** — idle time from `GetLastInputInfo`; the same `WallpaperWindow` plays full-screen on top.
- **Widgets** — clock/date from the system clock; weather from open-meteo (no key); CPU from `GetSystemTimes`, RAM from `GlobalMemoryStatusEx`, network from `NetworkInterface` byte counters.
- **Zooyie's own windows** — optional Mica backdrop via `DwmSetWindowAttribute`.

## What v1 does NOT do (honest limits)

- **No deep Start-menu / notification-centre / Explorer restyling.** Those need shell hooks (running code inside Explorer), which is out of scope for v1. The theme names describe the *look Zooyie applies with native APIs* — taskbar backdrop, accent, wallpaper — not a pixel-perfect copy of any mod.
- **The taskbar effect resets when Explorer restarts.** Zooyie re-applies the saved theme on startup; if Explorer crashes, re-open Zooyie or re-apply the theme.
- **Accent colour sometimes needs a sign-out/in** to show everywhere. The taskbar effect itself applies immediately.
- **Live wallpaper: the WorkerW dies if Explorer restarts** — re-apply from the Live Wallpaper tab. GIF is a 256-colour format, so GIF wallpaper can look flat or banded; video (MP4, H.264) looks far better. WebM may need the VP9 extension.
- **Window modifier cannot touch elevated (admin) windows** — Windows refuses, and Zooyie reports it instead of pretending it worked.
- **The mods on the shelf do not run inside Zooyie.** They need Windhawk to run.
- **Dynamic transparency and per-mode opacity both drive the taskbar.** When dynamic transparency is on, it wins while a window state changes; the active life mode's opacity is the base level it starts from.
- **Auto-pause re-pauses after a manual resume** if the fullscreen/battery/RDP condition is still active (checked every 5 seconds). Pause the wallpaper from the tab or tray to keep it paused.
- **The widgets window's weather needs internet** (open-meteo, no key). Offline it shows "unavailable". Stocks are not live: the widgets show the ticker feed line; live quotes need a data source and are not in v1.
- **No installer yet.** Run the published EXE directly (see below).
- **WPF cannot be compiled in a Linux sandbox** — the build happens on the Windows laptop (see below) or on GitHub Actions (see below).

## Gap list status (from the 28 Dec 2026 internet audit)

Easy gaps — **all DONE in v1**: E1 dynamic taskbar transparency · E2 Mica/Acrylic/Tabbed backdrop + corner style per window · E3 playlist / rotation + per-monitor wallpaper · E4 auto-pause (fullscreen / battery / RDP) · E5 desktop widgets (clock, weather, CPU/RAM/network, notes) · E6 hotkeys (Ctrl+Alt+T), minimise-to-tray, snap presets · E7 theme import/export/share · E8 live wallpaper as screensaver + wallpaper audio toggle · E9 desktop icons hide/show + Peek · E10 tray menu + "restore all" safety net + per-mode taskbar opacity.

Hard gaps — **surfaced smartly on the Mods page, not re-implemented** (they need shell hooks): H1 Start-menu restyle · H2 taskbar labels / height & icon size / top-vertical placement / dock islands · H3 custom taskbar clock · H4 taskbar interactions (scroll-volume, middle-click-close, thumbnail reorder, dock magnification) · H5 Explorer deep restyle · H6 Notification Centre / Settings restyle. Each names the mod that provides it, with "Install in Windhawk Explore" guidance; Export appears only where a local `.wh.cpp` already exists.

**H7 window animations — future, not in v1** (genie minimise, custom open/close/switch effects need DWM hooking).
**H8 full skinning / system-wide consistency and H9 shell replacement — out of scope** (system-file patching / replacing the taskbar is a different product).
**H10 web / interactive wallpapers — planned, not done.** A web-URL wallpaper needs a WebView2 host in the wallpaper window plus the WebView2 runtime on the machine; video/GIF covers v1.

## Project layout

```
Zooyie.sln
build-release.bat            double-click build + publish
.github/workflows/build.yml GitHub Actions cloud build (uploads Zooyie.exe)
src/Zooyie/
  Zooyie.csproj              WPF, net8.0-windows, x64, WinExe, single-file publish
  App.xaml(.cs)              palette, single-instance mutex, startup, tray wiring
  MainWindow.xaml(.cs)       control centre — the 5 sections, Ctrl+Alt+T hotkey, minimise-to-tray
  FloatingZoyaWindow.xaml(.cs)
  TickerWindow.xaml(.cs)
  WidgetsWindow.xaml(.cs)    E5 desktop widgets (clock, weather, CPU/RAM/network, notes)
  WallpaperWindow.xaml(.cs)  playback surface behind the icons
  Models/                    ThemeProfile, LifeMode, ZooyieSettings,
                             LiveWallpaperSettings, ModInfo, WindowInfo, SuggestedMod
  Services/                  ThemeEngine, WindowsLook, TaskbarGlass,
                             LifeModeService, TickerService, SettingsStore,
                             LiveWallpaperSettingsStore, WallpaperEngine,
                             StartupService, TrayIconService,
                             WindowModifierService, ModCatalog, SuggestedModCatalog,
                             DynamicTaskbarService (E1), DesktopIconService (E9),
                             ScreensaverService (E8)
  ViewModels/                MainViewModel, RelayCommand
  Assets/                    zooyie-logo.jpg, zooyie.ico
  Data/                      ticker-feed.json, Mods/*.wh.cpp (9 mod files)
```

Settings live in `%AppData%\Zooyie\` (`settings.json` + `live-wallpaper.json`).

## Build on the laptop (double-click)

1. Install the **.NET 8 SDK (x64)** — https://dotnet.microsoft.com/download/dotnet/8.0
2. Copy this `zooyie` folder to the laptop.
3. Double-click `build-release.bat` (or `dotnet build -c Release`, or open `Zooyie.sln` in Visual Studio 2022).
4. Run `publish\Zooyie.exe`.

## Build in the cloud (GitHub Actions — the .exe link)

No install needed on the laptop. This is how the user gets his `.exe`:

1. On GitHub, create a new repository (e.g. `zooyie`).
2. Push the **contents of this folder** as the root of that repo
   (`git init`, `git add .`, `git commit`, `git push`).
3. Open the repo's **Actions** tab — the `Build Zooyie` workflow runs on every
   push to `main` (or start it by hand with **Run workflow**).
4. When it finishes, open the run and download the artifact named **Zooyie** —
   it contains `Zooyie.exe`. Unzip it anywhere and run it.

The workflow (`.github/workflows/build.yml`) runs on `windows-latest`, sets up
the .NET 8 SDK, restores, builds Release, publishes a single-file x64 EXE,
and uploads it as the `Zooyie` artifact.

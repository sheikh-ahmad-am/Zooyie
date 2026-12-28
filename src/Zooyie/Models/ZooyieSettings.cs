using System.Text.Json.Serialization;

namespace Zooyie.Models;

/// <summary>
/// Everything Zooyie remembers between runs.
/// Stored as JSON at %AppData%\Zooyie\settings.json by SettingsStore.
/// </summary>
public class ZooyieSettings
{
    public string SelectedThemeName { get; set; } = "SimplyTransparent";

    /// <summary>Accent override (#RRGGBB). Empty = use the selected theme's accent.</summary>
    public string AccentColorHex { get; set; } = string.Empty;

    /// <summary>0-100. -1 = use the selected theme's level.</summary>
    public int TransparencyLevel { get; set; } = -1;

    /// <summary>Taskbar buttons: "left" or "center".</summary>
    public string TaskbarAlignment { get; set; } = "center";

    public bool FloatingZoyaEnabled { get; set; } = true;

    public double FloatingZoyaLeft { get; set; } = -1; // -1 = default (bottom right)

    public double FloatingZoyaTop { get; set; } = -1;

    public bool TickerEnabled { get; set; } = true;

    public bool AutoLifeModeEnabled { get; set; } = true;

    /// <summary>Manual life-mode override. Empty = automatic by time.</summary>
    public string ManualLifeMode { get; set; } = string.Empty;

    /// <summary>Dynamic taskbar transparency: opaque over maximised windows, clear on the desktop.</summary>
    public bool DynamicTransparencyEnabled { get; set; }

    /// <summary>Desktop widgets window (clock, weather, system, notes).</summary>
    public bool WidgetsEnabled { get; set; } = true;

    /// <summary>City for the weather widget (open-meteo geocoding, no key).</summary>
    public string WidgetCity { get; set; } = "Patna";

    /// <summary>Notes widget text.</summary>
    public string WidgetNote { get; set; } = string.Empty;

    /// <summary>Minimising the control centre hides it to the tray instead of the taskbar.</summary>
    public bool MinimizeToTray { get; set; } = true;

    /// <summary>Desktop icons hidden (E9).</summary>
    public bool DesktopIconsHidden { get; set; }

    public List<LifeMode> LifeModes { get; set; } = new()
    {
        new LifeMode
        {
            Name = "Study",
            StartHour = 6,
            EndHour = 16,
            AccentColorHex = "#C4B5FD",
            TransparencyLevel = 60,
            TickerText = "Study mode - focus time."
        },
        new LifeMode
        {
            Name = "Chill",
            StartHour = 16,
            EndHour = 22,
            AccentColorHex = "#B79CFA",
            TransparencyLevel = 80,
            TickerText = "Chill mode - take it easy, you earned it."
        },
        new LifeMode
        {
            Name = "Sleep",
            StartHour = 22,
            EndHour = 6,
            AccentColorHex = "#7C6BB0",
            TransparencyLevel = 30,
            TickerText = "Sleep mode - rest well. Tomorrow is Day 1 again."
        }
    };

    /// <summary>Widgets window position. -1 = default (top right).</summary>
    public double WidgetsLeft { get; set; } = -1;

    public double WidgetsTop { get; set; } = -1;

    [JsonIgnore]
    public bool HasWidgetsPosition => WidgetsLeft >= 0 && WidgetsTop >= 0;

    [JsonIgnore]
    public bool HasFloatingZoyaPosition => FloatingZoyaLeft >= 0 && FloatingZoyaTop >= 0;
}

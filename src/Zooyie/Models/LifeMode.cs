using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Zooyie.Models;

/// <summary>
/// One Auto Life Mode profile: a slice of the day with its own look.
/// Study / Chill / Sleep. Times are hour-of-day (0-23); a mode that
/// crosses midnight (Sleep 22:00-06:00) is handled by LifeModeService.
///
/// TransparencyLevel is observable: the control centre shows one opacity
/// slider per mode, and the view-model saves + applies it on change.
/// </summary>
public class LifeMode : INotifyPropertyChanged
{
    private string _accentColorHex = "#C4B5FD";
    private int _transparencyLevel = 60;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; set; } = string.Empty;

    /// <summary>Hour the mode starts (0-23).</summary>
    public int StartHour { get; set; }

    /// <summary>Hour the mode ends (0-23). May be smaller than StartHour (overnight).</summary>
    public int EndHour { get; set; }

    /// <summary>Accent colour as #RRGGBB while this mode is active.</summary>
    public string AccentColorHex
    {
        get => _accentColorHex;
        set => SetField(ref _accentColorHex, value);
    }

    /// <summary>Taskbar transparency (0 opaque – 100 clear) while this mode is active.</summary>
    public int TransparencyLevel
    {
        get => _transparencyLevel;
        set => SetField(ref _transparencyLevel, Math.Clamp(value, 0, 100));
    }

    /// <summary>Line the ticker shows while this mode is active.</summary>
    public string TickerText { get; set; } = string.Empty;

    /// <summary>Optional wallpaper file for this mode. Empty = keep current wallpaper.</summary>
    public string WallpaperPath { get; set; } = string.Empty;

    /// <summary>True when the given hour falls inside this mode's window.</summary>
    public bool ContainsHour(int hour)
    {
        if (StartHour == EndHour)
        {
            return true; // whole day
        }

        if (StartHour < EndHour)
        {
            return hour >= StartHour && hour < EndHour;
        }

        // Overnight window, e.g. 22:00 - 06:00.
        return hour >= StartHour || hour < EndHour;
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

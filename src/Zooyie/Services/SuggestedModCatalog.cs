using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// H1–H6, surfaced smartly: Zooyie does not re-implement shell hooks.
/// These mods do the hard parts; Zooyie lists them with install guidance.
/// Names and descriptions are public feature lists, not mod internals.
/// </summary>
public static class SuggestedModCatalog
{
    public static IReadOnlyList<SuggestedMod> All { get; } = new[]
    {
        new SuggestedMod
        {
            Name = "Windows 11 Start Menu Styler",
            Category = "H1 · Start",
            Description = "Full Start restyle: remove Recommended, compact and side-by-side layouts, community themes."
        },
        new SuggestedMod
        {
            Name = "Taskbar height and icon size",
            Category = "H2 · Taskbar",
            Description = "Taller taskbar and sharper, larger icons than stock."
        },
        new SuggestedMod
        {
            Name = "Taskbar Clock Customization",
            Category = "H3 · Taskbar",
            Description = "Custom date/time format, seconds, weather, CPU/RAM and media info in the clock area."
        },
        new SuggestedMod
        {
            Name = "Taskbar Volume Control",
            Category = "H4 · Taskbar",
            Description = "Scroll on the taskbar to change the volume."
        },
        new SuggestedMod
        {
            Name = "Middle click to close",
            Category = "H4 · Taskbar",
            Description = "Middle-click a taskbar button to close its app."
        },
        new SuggestedMod
        {
            Name = "Taskbar Thumbnail Reorder",
            Category = "H4 · Taskbar",
            Description = "Drag taskbar thumbnails to reorder windows."
        },
        new SuggestedMod
        {
            Name = "Windows 11 File Explorer Styler",
            Category = "H5 · Explorer",
            Description = "Themed tab bar, command bar and navigation area."
        },
        new SuggestedMod
        {
            Name = "Windows 11 Notification Center Styler",
            Category = "H6 · Notification Centre",
            Description = "Community themes for the notification centre."
        }
    };
}

namespace Zooyie.Models;

/// <summary>One running top-level window, for the Window Modifier tab.</summary>
public class WindowInfo
{
    public IntPtr Hwnd { get; set; }

    public string Title { get; set; } = string.Empty;

    public string ProcessName { get; set; } = string.Empty;

    /// <summary>What the list shows: "Notepad  —  notepad".</summary>
    public string Display => $"{Title}  —  {ProcessName}";
}

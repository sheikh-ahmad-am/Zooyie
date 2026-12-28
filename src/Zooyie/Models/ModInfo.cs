namespace Zooyie.Models;

/// <summary>
/// One bundled mod on the Mods shelf. Name/description come from the
/// mod file's own header block only — Zooyie never runs the mod itself.
/// </summary>
public class ModInfo
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Version { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    /// <summary>File name under Data/Mods, e.g. "taskbar-dock-animation.wh.cpp".</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>One-line credit, e.g. "v1.8.1 by m417z".</summary>
    public string Credit
    {
        get
        {
            var version = string.IsNullOrEmpty(Version) ? string.Empty : "v" + Version;
            var author = string.IsNullOrEmpty(Author) ? string.Empty : " by " + Author;
            return (version + author).Trim();
        }
    }
}

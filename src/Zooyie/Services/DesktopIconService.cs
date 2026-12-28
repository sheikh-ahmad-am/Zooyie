using System.Reflection;
using System.Runtime.InteropServices;

namespace Zooyie.Services;

/// <summary>
/// E9 — Desktop icons, lite. Hide/show the desktop icons through the
/// shell's own setting (SHGetSetSettings), and "Peek at the desktop"
/// through the Shell.Application ToggleDesktop call. No hooks, no hacks.
/// </summary>
public static class DesktopIconService
{
    private const uint SSF_HIDEICONS = 0x00004000;
    private const uint HideIconsBit = 0x1000; // fHideIcons is bit 12 of SHELLSTATE

    // SHELLSTATE is 9 DWORDs; the first holds the bitfields. The struct is
    // deliberately full-size so the shell never writes past it.
    [StructLayout(LayoutKind.Sequential)]
    private struct ShellState
    {
        public uint Bits;
        public uint Pad1;
        public uint Pad2;
        public uint Pad3;
        public uint Pad4;
        public uint Pad5;
        public uint Pad6;
        public uint Pad7;
        public uint Pad8;
    }

    [DllImport("shell32.dll")]
    private static extern void SHGetSetSettings(ref ShellState lpss, uint dwMask, bool bSet);

    public static bool AreIconsHidden()
    {
        try
        {
            var state = new ShellState();
            SHGetSetSettings(ref state, SSF_HIDEICONS, false);
            return (state.Bits & HideIconsBit) != 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool SetIconsHidden(bool hidden)
    {
        try
        {
            var state = new ShellState();
            SHGetSetSettings(ref state, SSF_HIDEICONS, false);
            state.Bits = hidden ? state.Bits | HideIconsBit : state.Bits & ~HideIconsBit;
            SHGetSetSettings(ref state, SSF_HIDEICONS, true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Shows the desktop (minimises everything) — the "Peek" action.</summary>
    public static bool PeekDesktop()
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null)
            {
                return false;
            }

            object? shell = Activator.CreateInstance(shellType);
            shellType.InvokeMember("ToggleDesktop", BindingFlags.InvokeMethod, null, shell, null);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

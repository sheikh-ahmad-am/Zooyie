using System.Runtime.InteropServices;
using Zooyie.Models;

namespace Zooyie.Services;

/// <summary>
/// Taskbar composition via the public SetWindowCompositionAttribute API
/// (the same technique used by well-known transparency tools).
/// It targets the taskbar window (Shell_TrayWnd) only.
///
/// Honest limits:
/// - This changes the taskbar's backdrop, not the Start menu, the
///   notification centre, or Explorer. Those need shell hooks (out of v1).
/// - Explorer resets the composition when it restarts. Zooyie re-applies
///   the saved theme on startup and whenever the theme changes.
/// </summary>
public static class TaskbarGlass
{
    private enum AccentState
    {
        Disabled = 0,
        EnableGradient = 1,
        EnableTransparentGradient = 2,
        EnableBlurBehind = 3,
        EnableAcrylicBlurBehind = 4
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public AccentState AccentState;
        public int AccentFlags;
        public uint GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    private const int WCA_ACCENT_POLICY = 19;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    /// <summary>
    /// Applies the effect to the taskbar.
    /// transparencyLevel: 0 = opaque, 100 = fully clear.
    /// </summary>
    public static bool ApplyEffect(TaskbarEffect effect, int transparencyLevel)
    {
        var tray = FindWindow("Shell_TrayWnd", null);
        if (tray == IntPtr.Zero)
        {
            return false;
        }

        var state = effect switch
        {
            TaskbarEffect.Transparent => AccentState.EnableTransparentGradient,
            TaskbarEffect.Acrylic => AccentState.EnableAcrylicBlurBehind,
            TaskbarEffect.Blur => AccentState.EnableBlurBehind,
            _ => AccentState.Disabled
        };

        // Alpha for the tint: 0 = opaque, 100 = fully clear.
        int clamped = Math.Clamp(transparencyLevel, 0, 100);
        byte alpha = (byte)(255 - (int)(clamped / 100.0 * 255));
        if (state == AccentState.EnableAcrylicBlurBehind && alpha < 0x20)
        {
            // Keep acrylic visible; a zero alpha makes it vanish entirely.
            alpha = 0x20;
        }

        uint gradientColor = ((uint)alpha << 24); // black tint, alpha in the top byte

        var policy = new AccentPolicy
        {
            AccentState = state,
            AccentFlags = 0,
            GradientColor = gradientColor,
            AnimationId = 0
        };

        int size = Marshal.SizeOf(policy);
        IntPtr ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(policy, ptr, false);
            var data = new WindowCompositionAttributeData
            {
                Attribute = WCA_ACCENT_POLICY,
                Data = ptr,
                SizeOfData = size
            };
            return SetWindowCompositionAttribute(tray, ref data) != 0;
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    /// <summary>Restores the Windows default taskbar backdrop.</summary>
    public static bool Clear()
    {
        return ApplyEffect(TaskbarEffect.None, 0);
    }
}

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using WinFormsForm = System.Windows.Forms.Form;

namespace Anchor.Desktop;

/// <summary>
/// Asks DWM for a dark caption on existing captioned windows. Does not change
/// WindowStyle, size, placement, Topmost, focus, or dismiss behavior.
/// </summary>
internal static class DesktopTitleBarChrome
{
    private static readonly HashSet<IntPtr> Applied = new();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int dwAttribute,
        ref int pvAttribute,
        int cbAttribute);

    public static void Attach(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            try { Apply(new WindowInteropHelper(window).Handle); }
            catch { /* fail soft */ }
        };
    }

    public static void Attach(WinFormsForm form)
    {
        form.HandleCreated += (_, _) =>
        {
            try { Apply(form.Handle); }
            catch { /* fail soft */ }
        };
    }

    public static void Apply(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        lock (Applied)
        {
            if (!Applied.Add(hwnd)) return;
        }

        try
        {
            var build = TryGetWindowsBuild();
            if (build > 0 && !DesktopTitleBarTheme.SupportsImmersiveDarkMode(build))
                return;

            var dark = DesktopTitleBarTheme.ImmersiveDarkModeOn;
            var attr = build > 0
                ? DesktopTitleBarTheme.ImmersiveDarkModeAttribute(build)
                : DesktopTitleBarTheme.DwmwaUseImmersiveDarkMode;

            var hr = TrySet(hwnd, attr, dark);
            if (hr != 0 && attr != DesktopTitleBarTheme.DwmwaUseImmersiveDarkModeBefore20H1)
                TrySet(hwnd, DesktopTitleBarTheme.DwmwaUseImmersiveDarkModeBefore20H1, dark);

            if (build <= 0 || DesktopTitleBarTheme.SupportsCaptionColors(build))
            {
                TrySet(hwnd, DesktopTitleBarTheme.DwmwaCaptionColor, DesktopTitleBarTheme.CaptionColorRef);
                TrySet(hwnd, DesktopTitleBarTheme.DwmwaTextColor, DesktopTitleBarTheme.TextColorRef);
            }
        }
        catch
        {
            /* older Windows or DWM unavailable */
        }
    }

    private static int TrySet(IntPtr hwnd, int attr, int value)
    {
        try
        {
            return DwmSetWindowAttribute(
                hwnd,
                attr,
                ref value,
                DesktopTitleBarTheme.AttributeValueBytes);
        }
        catch
        {
            return -1;
        }
    }

    private static int TryGetWindowsBuild()
    {
        try
        {
            var info = new NativeMethods.OSVERSIONINFOEX
            {
                dwOSVersionInfoSize = Marshal.SizeOf<NativeMethods.OSVERSIONINFOEX>()
            };
            if (NativeMethods.RtlGetVersion(ref info) == 0)
                return info.dwBuildNumber;
        }
        catch
        {
            /* ignore */
        }

        return 0;
    }
}

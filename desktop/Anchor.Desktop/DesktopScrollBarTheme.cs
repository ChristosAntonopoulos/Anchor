namespace Anchor.Desktop;

/// <summary>
/// UI-free dark tokens for scoped WPF ScrollViewer vertical scrollbars only.
/// Track stays on the dark window/surface range. Thumb stays on border/muted.
/// MessageBox, OpenFileDialog, pin Rename, on-track dialog, tray/pin-dock menus,
/// WPF buttons, and OverlayForm stay on their own chrome.
/// </summary>
internal static class DesktopScrollBarTheme
{
    public const string TrackHex = "#0B0F14";
    public const string TrackSurfaceHex = "#151B24";
    public const string ThumbHex = "#1E2733";
    public const string ThumbHoverHex = "#8B98A8";
    public const double ThinWidth = 8;

    public static (byte R, byte G, byte B) TrackRgb => (0x0B, 0x0F, 0x14);
    public static (byte R, byte G, byte B) TrackSurfaceRgb => (0x15, 0x1B, 0x24);
    public static (byte R, byte G, byte B) ThumbRgb => (0x1E, 0x27, 0x33);
    public static (byte R, byte G, byte B) ThumbHoverRgb => (0x8B, 0x98, 0xA8);

    /// <summary>True when every channel stays below the light Windows chrome range.</summary>
    public static bool IsDark((byte R, byte G, byte B) rgb)
        => rgb.R < 0x40 && rgb.G < 0x50 && rgb.B < 0x60;

    public static bool IsLight((byte R, byte G, byte B) rgb)
        => rgb.R >= 0xC0 && rgb.G >= 0xC0 && rgb.B >= 0xC0;

    public static bool IsThin(double width)
        => width > 0 && width <= ThinWidth;

    /// <summary>Thumb is visible on the dark track and is not light Windows chrome.</summary>
    public static bool ThumbVisibleOnTrack()
        => ThumbRgb != TrackRgb
           && ThumbRgb != TrackSurfaceRgb
           && ThumbHoverRgb != ThumbRgb
           && ThumbHoverRgb != TrackRgb
           && !IsLight(ThumbRgb)
           && !IsLight(ThumbHoverRgb)
           && !IsLight(TrackRgb)
           && !IsLight(TrackSurfaceRgb);

    public static bool TrackStaysDark()
        => IsDark(TrackRgb) && IsDark(TrackSurfaceRgb) && IsDark(ThumbRgb);
}

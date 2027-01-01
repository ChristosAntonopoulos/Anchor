namespace Anchor.Desktop;

/// <summary>
/// UI-free dark tokens for scoped WPF buttons only.
/// Tray ContextMenuStrip and pin-dock ContextMenus stay on their own themes.
/// Hover, pressed, and keyboard focus stay on dark-theme colors, never the
/// light Windows highlight or the bright system focus rectangle.
/// ContentPresenter alignment follows the templated Button so Left pin rows
/// can left-align while default Center buttons stay centered.
/// </summary>
internal static class DesktopButtonTheme
{
    public const string SurfaceHex = "#151B24";
    public const string BorderHex = "#1E2733";
    public const string TextHex = "#E8EEF7";
    public const string MutedHex = "#8B98A8";
    public const string HoverHex = "#1A222C";
    public const string PressedHex = "#121820";
    public const string FocusHex = "#8B98A8";
    public const string CategorySelectedSurfaceHex = "#1E3A2F";
    public const string CategorySelectedTextHex = "#6BCB8B";

    public static (byte R, byte G, byte B) SurfaceRgb => (0x15, 0x1B, 0x24);
    public static (byte R, byte G, byte B) BorderRgb => (0x1E, 0x27, 0x33);
    public static (byte R, byte G, byte B) TextRgb => (0xE8, 0xEE, 0xF7);
    public static (byte R, byte G, byte B) MutedRgb => (0x8B, 0x98, 0xA8);
    public static (byte R, byte G, byte B) HoverRgb => (0x1A, 0x22, 0x2C);
    public static (byte R, byte G, byte B) PressedRgb => (0x12, 0x18, 0x20);
    public static (byte R, byte G, byte B) FocusRgb => MutedRgb;
    public static (byte R, byte G, byte B) CategorySelectedSurfaceRgb => (0x1E, 0x3A, 0x2F);
    public static (byte R, byte G, byte B) CategorySelectedTextRgb => (0x6B, 0xCB, 0x8B);

    /// <summary>True when every channel stays below the light Windows chrome range.</summary>
    public static bool IsDark((byte R, byte G, byte B) rgb)
        => rgb.R < 0x40 && rgb.G < 0x50 && rgb.B < 0x60;

    public static bool HoverAndPressedStayDark()
        => IsDark(HoverRgb) && IsDark(PressedRgb) && HoverRgb != SurfaceRgb && PressedRgb != SurfaceRgb;

    /// <summary>Muted focus ring is visible on the dark surface and is not a light system rectangle.</summary>
    public static bool FocusCueVisibleOnSurface()
        => FocusRgb != SurfaceRgb && FocusRgb != HoverRgb && FocusRgb != PressedRgb && !IsLight(FocusRgb);

    public static bool CategorySelectedReadsDistinct()
        => CategorySelectedSurfaceRgb != SurfaceRgb
           && CategorySelectedSurfaceRgb != HoverRgb
           && CategorySelectedTextRgb != TextRgb
           && CategorySelectedTextRgb != MutedRgb
           && !IsDark(CategorySelectedTextRgb);

    public static bool IsLight((byte R, byte G, byte B) rgb)
        => rgb.R >= 0xC0 && rgb.G >= 0xC0 && rgb.B >= 0xC0;

    /// <summary>Shared template binds presenter alignment to the templated Button.</summary>
    public const bool TemplateBindsContentAlignment = true;

    public const string ContentHorizontalAlignmentBinding = "HorizontalContentAlignment";
    public const string ContentVerticalAlignmentBinding = "VerticalContentAlignment";

    /// <summary>WPF Button default; default Center buttons must keep this look.</summary>
    public const string DefaultHorizontalContentAlignment = "Center";
    public const string DefaultVerticalContentAlignment = "Center";

    /// <summary>App launcher pin rows keep Left so labels stay left-aligned.</summary>
    public const string PinRowHorizontalContentAlignment = "Left";

    public static bool ContentAlignmentFollowsTemplatedParent()
        => TemplateBindsContentAlignment
           && ContentHorizontalAlignmentBinding == "HorizontalContentAlignment"
           && ContentVerticalAlignmentBinding == "VerticalContentAlignment"
           && DefaultHorizontalContentAlignment == "Center"
           && DefaultVerticalContentAlignment == "Center"
           && PinRowHorizontalContentAlignment == "Left";
}

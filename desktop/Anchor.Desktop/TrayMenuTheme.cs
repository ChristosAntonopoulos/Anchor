namespace Anchor.Desktop;

/// <summary>
/// UI-free dark theme tokens for the tray ContextMenuStrip only.
/// Pin-dock WPF menus stay on PinDockMenuTheme. Labels stay on Segoe UI so
/// private-use icon glyphs never paint as missing-glyph boxes.
/// </summary>
internal static class TrayMenuTheme
{
    public const string SurfaceHex = "#151B24";
    public const string BorderHex = "#1E2733";
    public const string TextHex = "#E8EEF7";
    public const string MutedHex = "#8B98A8";
    public const string HoverHex = "#1A222C";
    public const string LabelFontName = "Segoe UI";

    public static (byte R, byte G, byte B) SurfaceRgb => (0x15, 0x1B, 0x24);
    public static (byte R, byte G, byte B) BorderRgb => (0x1E, 0x27, 0x33);
    public static (byte R, byte G, byte B) TextRgb => (0xE8, 0xEE, 0xF7);
    public static (byte R, byte G, byte B) MutedRgb => (0x8B, 0x98, 0xA8);
    public static (byte R, byte G, byte B) HoverRgb => (0x1A, 0x22, 0x2C);

    /// <summary>Checked tray rows (Start with Windows, Enforce PC lock) use this mark.</summary>
    public static (byte R, byte G, byte B) CheckMarkRgb => TextRgb;

    /// <summary>Dark separators stay visible on the surface without using the light system line.</summary>
    public static (byte R, byte G, byte B) SeparatorRgb => MutedRgb;

    public static bool IsIconFontName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return name.Contains("Fluent", StringComparison.OrdinalIgnoreCase)
               || name.Contains("MDL2", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>True when the check mark is a different color from the dark surface.</summary>
    public static bool CheckMarkVisibleOnSurface()
        => CheckMarkRgb != SurfaceRgb && CheckMarkRgb != HoverRgb;
}

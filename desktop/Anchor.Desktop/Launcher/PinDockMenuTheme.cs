namespace Anchor.Desktop.Launcher;

/// <summary>
/// UI-free dark theme tokens for pin-dock WPF ContextMenus only.
/// Tray ContextMenuStrip is unchanged. Labels stay on Segoe UI so private-use
/// icon glyphs never paint as missing-glyph boxes.
/// </summary>
internal static class PinDockMenuTheme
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

    public static bool IsIconFontName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return name.Contains("Fluent", StringComparison.OrdinalIgnoreCase)
               || name.Contains("MDL2", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>ASCII prefix plus label so every pin-dock row stays readable on Segoe UI.</summary>
    public static string ItemLabel(string ascii, string text)
        => $"{ascii}  {text}";
}

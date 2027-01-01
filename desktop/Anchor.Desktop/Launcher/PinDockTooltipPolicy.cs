namespace Anchor.Desktop.Launcher;

/// <summary>
/// UI-free pin-dock tooltip text and dark theme tokens.
/// Truncated labels (&gt;10 chars) get the full pin.Label. Missing Chrome keeps
/// the displayed "Chrome (not found)" text. Normal hover tooltip only:
/// no OverlayForm, no TopMost, hide when the pointer leaves.
/// </summary>
internal static class PinDockTooltipPolicy
{
    public const int TruncateAfter = 10;
    public const string TruncationEllipsis = "…";
    public const string MissingChromeLabel = "Chrome (not found)";
    public const string SurfaceHex = "#151B24";
    public const string FormSurfaceHex = "#0B0F14";
    public const string TextHex = "#E8EEF7";
    public const string BorderHex = "#1E2733";
    public const string LabelFontName = "Segoe UI";

    public const bool UsesOverlayForm = false;
    public const bool UsesTopMost = false;
    public const bool StaysOpenAfterPointerLeave = false;

    public static (byte R, byte G, byte B) SurfaceRgb => (0x15, 0x1B, 0x24);
    public static (byte R, byte G, byte B) FormSurfaceRgb => (0x0B, 0x0F, 0x14);
    public static (byte R, byte G, byte B) TextRgb => (0xE8, 0xEE, 0xF7);
    public static (byte R, byte G, byte B) BorderRgb => (0x1E, 0x27, 0x33);

    /// <summary>Same dock caption as BuildPinButton; truncation length is unchanged.</summary>
    public static string DisplayLabel(string? id, string? label, bool missing)
    {
        label ??= "";
        if (IsMissingChrome(id, missing))
            return MissingChromeLabel;
        return label.Length > TruncateAfter
            ? label[..TruncateAfter] + TruncationEllipsis
            : label;
    }

    public static bool NeedsTooltip(string? id, string? label, bool missing)
        => TooltipText(id, label, missing) != null;

    /// <summary>
    /// Full pin.Label when the caption is truncated. Missing Chrome may use
    /// the same "Chrome (not found)" caption. Null when no tooltip is needed.
    /// Does not invent a name.
    /// </summary>
    public static string? TooltipText(string? id, string? label, bool missing)
    {
        label ??= "";
        if (IsMissingChrome(id, missing))
            return MissingChromeLabel;

        if (label.Length > TruncateAfter)
            return label;

        return null;
    }

    public static bool IsMissingChrome(string? id, bool missing)
        => missing && string.Equals(id, "chrome", StringComparison.OrdinalIgnoreCase);

    public static bool ThemeIsDark()
        => IsDark(SurfaceRgb) && IsDark(FormSurfaceRgb) && IsDark(BorderRgb) && !IsDark(TextRgb);

    public static bool IsDark((byte R, byte G, byte B) rgb)
        => rgb.R < 0x40 && rgb.G < 0x50 && rgb.B < 0x60;

    public static bool NormalHoverTooltipOnly()
        => !UsesOverlayForm && !UsesTopMost && !StaysOpenAfterPointerLeave;
}

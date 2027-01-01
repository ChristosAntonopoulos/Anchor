namespace Anchor.Desktop;

/// <summary>
/// UI-free dark theme tokens and Yes/No mapping for the on-track WinForms dialog only.
/// Program.cs already-running MessageBox, OpenFileDialog, pin Rename, tray/pin-dock
/// menus, and WPF buttons stay on their own themes. The dialog stays a small normal
/// window: never fullscreen, TopMost, or an overlay.
/// </summary>
internal static class OnTrackDialogTheme
{
    public const string Title = "Anchor — On track";
    public const string Question = "Are you on track?";
    public const string YesLabel = "Yes";
    public const string NoLabel = "No";

    public const string FormHex = "#0B0F14";
    public const string SurfaceHex = "#151B24";
    public const string ButtonHex = "#151B24";
    public const string BorderHex = "#1E2733";
    public const string TextHex = "#E8EEF7";
    public const string MutedHex = "#8B98A8";
    public const string HoverHex = "#1A222C";
    public const string PressedHex = "#121820";
    public const string FocusHex = "#8B98A8";

    public const int Width = 360;
    public const int Height = 148;

    public const bool AllowTopmost = false;
    public const bool AllowFullscreen = false;
    public const bool AllowOverlay = false;

    /// <summary>
    /// The Yes/No dialog must not use the lock overlay as its modal owner.
    /// OverlayForm is TopMost and fullscreen; owning it disables overlay
    /// Esc/Dismiss, and a non-TopMost dialog can hide behind that overlay.
    /// </summary>
    public const bool UseLockOverlayAsOwner = false;
    public const bool PromptOwnerAllowTopmost = false;

    public const string YesAnswer = "yes";
    public const string NoAnswer = "no";

    public static (byte R, byte G, byte B) FormRgb => (0x0B, 0x0F, 0x14);
    public static (byte R, byte G, byte B) SurfaceRgb => (0x15, 0x1B, 0x24);
    public static (byte R, byte G, byte B) ButtonRgb => (0x15, 0x1B, 0x24);
    public static (byte R, byte G, byte B) BorderRgb => (0x1E, 0x27, 0x33);
    public static (byte R, byte G, byte B) TextRgb => (0xE8, 0xEE, 0xF7);
    public static (byte R, byte G, byte B) MutedRgb => (0x8B, 0x98, 0xA8);
    public static (byte R, byte G, byte B) HoverRgb => (0x1A, 0x22, 0x2C);
    public static (byte R, byte G, byte B) PressedRgb => (0x12, 0x18, 0x20);
    public static (byte R, byte G, byte B) FocusRgb => MutedRgb;

    /// <summary>True when every channel stays below the light Windows chrome range.</summary>
    public static bool IsDark((byte R, byte G, byte B) rgb)
        => rgb.R < 0x40 && rgb.G < 0x50 && rgb.B < 0x60;

    public static bool IsLight((byte R, byte G, byte B) rgb)
        => rgb.R >= 0xC0 && rgb.G >= 0xC0 && rgb.B >= 0xC0;

    public static bool HoverAndPressedStayDark()
        => IsDark(HoverRgb) && IsDark(PressedRgb) && HoverRgb != ButtonRgb && PressedRgb != ButtonRgb;

    /// <summary>Muted focus ring is visible on the dark surface and is not a light system rectangle.</summary>
    public static bool FocusCueVisibleOnSurface()
        => FocusRgb != ButtonRgb && FocusRgb != HoverRgb && FocusRgb != PressedRgb && !IsLight(FocusRgb);

    public static bool StaysSmallAndDismissible()
        => !AllowTopmost && !AllowFullscreen && !AllowOverlay
           && !UseLockOverlayAsOwner && !PromptOwnerAllowTopmost
           && Width <= 480 && Height <= 200;

    /// <summary>
    /// Only DialogResult.Yes records "yes". No, Esc, and window close record "no".
    /// <paramref name="dialogResultName"/> is the DialogResult enum name, or null when unset.
    /// </summary>
    public static string AnswerFromDialogResult(string? dialogResultName)
        => string.Equals(dialogResultName, "Yes", StringComparison.Ordinal) ? YesAnswer : NoAnswer;
}

namespace Anchor.Desktop;

/// <summary>
/// UI-free DWM dark title-bar tokens and the captioned-window allow list.
/// OverlayForm, HomeLayerWindow, Program.cs MessageBox, OpenFileDialog,
/// tray/pin-dock menus, buttons, scrollbars, and already-styled dialog
/// bodies stay on their own chrome. Older Windows fail soft.
/// </summary>
internal static class DesktopTitleBarTheme
{
    public const int DwmwaUseImmersiveDarkMode = 20;
    public const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    public const int DwmwaCaptionColor = 35;
    public const int DwmwaTextColor = 36;

    public const int ImmersiveDarkModeOn = 1;
    public const int AttributeValueBytes = 4;

    public const int Windows10_1809Build = 17763;
    public const int Windows10_20H1Build = 19041;
    public const int Windows11Build = 22000;

    public const string CaptionHex = "#0B0F14";
    public const string TextHex = "#E8EEF7";

    public const bool ChangeWindowStyle = false;
    public const bool UseCustomChrome = false;
    public const bool PollOrAnimate = false;

    public static readonly string[] SupportedWindows =
    {
        "ShellWindow",
        "AppLauncherWindow",
        "FocusTimerWindow",
        "QuickAddTaskWindow",
        "OnTrackDialog",
        "PinRenameDialog"
    };

    public static readonly string[] ExcludedWindows =
    {
        "OverlayForm",
        "HomeLayerWindow",
        "MessageBox",
        "OpenFileDialog"
    };

    public static (byte R, byte G, byte B) CaptionRgb => (0x0B, 0x0F, 0x14);
    public static (byte R, byte G, byte B) TextRgb => (0xE8, 0xEE, 0xF7);

    /// <summary>Win32 COLORREF is 0x00BBGGRR.</summary>
    public static int CaptionColorRef => ToColorRef(CaptionRgb);
    public static int TextColorRef => ToColorRef(TextRgb);

    public static int ToColorRef((byte R, byte G, byte B) rgb)
        => rgb.R | (rgb.G << 8) | (rgb.B << 16);

    public static bool SupportsImmersiveDarkMode(int windowsBuild)
        => windowsBuild >= Windows10_1809Build;

    public static int ImmersiveDarkModeAttribute(int windowsBuild)
        => windowsBuild >= Windows10_20H1Build
            ? DwmwaUseImmersiveDarkMode
            : DwmwaUseImmersiveDarkModeBefore20H1;

    public static bool SupportsCaptionColors(int windowsBuild)
        => windowsBuild >= Windows11Build;

    public static bool IsSupportedWindow(string? name)
        => name != null && Array.IndexOf(SupportedWindows, name) >= 0;

    public static bool IsExcludedWindow(string? name)
        => name != null && Array.IndexOf(ExcludedWindows, name) >= 0;

    public static bool StaysOnExistingChrome()
        => !ChangeWindowStyle && !UseCustomChrome && !PollOrAnimate;
}

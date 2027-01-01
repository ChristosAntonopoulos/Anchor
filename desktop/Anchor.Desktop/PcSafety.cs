namespace Anchor.Desktop;

/// <summary>
/// PC lock overlay policy. Enforcement stays off unless the user explicitly opts in.
/// A shown overlay can be dismissed instantly; dismiss sticks until the lock condition clears.
/// </summary>
internal static class PcSafety
{
    public static bool MayShowLockOverlay(
        bool desktopLockEnforcement,
        bool statusOk,
        bool shouldBlock,
        bool userDismissed)
    {
        if (!desktopLockEnforcement) return false;
        if (!statusOk) return false;
        if (!shouldBlock) return false;
        if (userDismissed) return false;
        return true;
    }

    /// <summary>Clear a user dismiss once the lock/focus/cap condition is no longer active.</summary>
    public static bool ShouldClearDismiss(bool shouldBlock) => !shouldBlock;

    /// <summary>
    /// Raise the opted-in lock overlay to HWND_TOPMOST only on the first show.
    /// EvaluateOverlay runs every second; reasserting TOPMOST + SWP_SHOWWINDOW
    /// fights Alt+Tab and can steal focus. Esc / Dismiss / Alt+F4 still hide it.
    /// </summary>
    public static bool ShouldRaiseLockOverlayTopmost(bool overlayAlreadyVisible)
        => !overlayAlreadyVisible;

    /// <summary>RegisterHotKey id for the emergency-exit chord. Not a keyboard hook.</summary>
    public const int EmergencyExitHotkeyId = 0x51A1;

    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;
    public const uint ModNoRepeat = 0x4000;
    public const uint VkQ = 0x51;

    /// <summary>RegisterHotKey modifiers for Ctrl+Alt+Shift+Q (includes MOD_NOREPEAT).</summary>
    public static uint EmergencyExitModifiers => ModAlt | ModControl | ModShift | ModNoRepeat;

    public static uint EmergencyExitVirtualKey => VkQ;

    /// <summary>
    /// True only for Ctrl+Alt+Shift+Q. Missing Shift, a different key, or the Win key is not the combo.
    /// MOD_NOREPEAT is ignored so WM_HOTKEY lParam can be checked the same way.
    /// </summary>
    public static bool IsEmergencyExitHotkey(uint modifiers, uint virtualKey)
    {
        if (virtualKey != VkQ) return false;
        var chord = modifiers & (ModAlt | ModControl | ModShift | ModWin);
        return chord == (ModAlt | ModControl | ModShift);
    }

    public const string SafeCliFlag = "--safe";
    public const string NoHomeCliFlag = "--no-home";

    /// <summary>GetAsyncKeyState high bit: key is currently down. Not a keyboard hook.</summary>
    public static bool IsShiftKeyStateDown(short asyncKeyState) => (asyncKeyState & 0x8000) != 0;

    public static bool HasCliFlag(IEnumerable<string>? args, string flag)
    {
        if (args == null || string.IsNullOrWhiteSpace(flag)) return false;
        foreach (var arg in args)
        {
            if (string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static bool HasNoHomeCli(IEnumerable<string>? args) => HasCliFlag(args, NoHomeCliFlag);

    public static bool HasSafeCli(IEnumerable<string>? args) => HasCliFlag(args, SafeCliFlag);

    /// <summary>
    /// Tray-only start: skip auto home layer / window mode so Windows stays usable.
    /// --no-home, --safe, or Shift held at launch. Does not persist home.off.
    /// </summary>
    public static bool ShouldStartTrayOnly(bool noHomeCli, bool safeCli, bool shiftHeld)
        => noHomeCli || safeCli || shiftHeld;

    public static string TrayOnlyStartReason(bool noHomeCli, bool safeCli, bool shiftHeld)
    {
        if (noHomeCli) return NoHomeCliFlag;
        if (safeCli) return SafeCliFlag;
        if (shiftHeld) return "Shift";
        return "";
    }
}

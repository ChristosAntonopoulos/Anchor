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
}

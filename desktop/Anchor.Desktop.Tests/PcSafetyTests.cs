using Anchor.Desktop;
using Xunit;

namespace Anchor.Desktop.Tests;

public class PcSafetyTests
{
    [Fact]
    public void Overlay_stays_off_when_enforcement_is_not_opted_in()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
    }

    [Fact]
    public void Overlay_requires_successful_status_even_when_opted_in()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: true,
            statusOk: false,
            shouldBlock: true,
            userDismissed: false));
    }

    [Fact]
    public void Overlay_may_show_only_after_explicit_opt_in_and_clear_reason()
    {
        Assert.True(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: true,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
    }

    [Fact]
    public void Dismiss_hides_overlay_until_the_lock_condition_clears()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: true,
            statusOk: true,
            shouldBlock: true,
            userDismissed: true));

        Assert.True(PcSafety.ShouldClearDismiss(shouldBlock: false));
        Assert.False(PcSafety.ShouldClearDismiss(shouldBlock: true));

        Assert.True(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: true,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
    }

    [Fact]
    public void Overlay_does_not_show_when_there_is_no_lock_reason()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: true,
            statusOk: true,
            shouldBlock: false,
            userDismissed: false));
    }

    [Fact]
    public void Emergency_exit_combo_is_ctrl_alt_shift_q()
    {
        Assert.Equal(0x51u, PcSafety.EmergencyExitVirtualKey);
        Assert.Equal(
            PcSafety.ModControl | PcSafety.ModAlt | PcSafety.ModShift | PcSafety.ModNoRepeat,
            PcSafety.EmergencyExitModifiers);
        Assert.True(PcSafety.IsEmergencyExitHotkey(
            PcSafety.ModControl | PcSafety.ModAlt | PcSafety.ModShift,
            PcSafety.VkQ));
        Assert.True(PcSafety.IsEmergencyExitHotkey(
            PcSafety.EmergencyExitModifiers,
            PcSafety.VkQ));
    }

    [Fact]
    public void Emergency_exit_ignores_partial_or_wrong_chords()
    {
        Assert.False(PcSafety.IsEmergencyExitHotkey(
            PcSafety.ModControl | PcSafety.ModAlt,
            PcSafety.VkQ));
        Assert.False(PcSafety.IsEmergencyExitHotkey(
            PcSafety.ModControl | PcSafety.ModAlt | PcSafety.ModShift,
            0x57)); // W
        Assert.False(PcSafety.IsEmergencyExitHotkey(
            PcSafety.ModControl | PcSafety.ModAlt | PcSafety.ModShift | PcSafety.ModWin,
            PcSafety.VkQ));
        Assert.False(PcSafety.IsEmergencyExitHotkey(0, PcSafety.VkQ));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_emergency_exit_is_added()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
    }

    [Fact]
    public void Safe_cli_flag_is_case_insensitive_and_distinct_from_no_home()
    {
        Assert.True(PcSafety.HasSafeCli(new[] { "--safe" }));
        Assert.True(PcSafety.HasSafeCli(new[] { "--SAFE" }));
        Assert.False(PcSafety.HasSafeCli(new[] { "--no-home" }));
        Assert.False(PcSafety.HasSafeCli(new[] { "-safe" }));
        Assert.False(PcSafety.HasSafeCli(null));
        Assert.True(PcSafety.HasNoHomeCli(new[] { "--no-home" }));
        Assert.False(PcSafety.HasNoHomeCli(new[] { "--safe" }));
    }

    [Fact]
    public void Shift_key_state_high_bit_means_held()
    {
        Assert.True(PcSafety.IsShiftKeyStateDown(unchecked((short)0x8000)));
        Assert.True(PcSafety.IsShiftKeyStateDown(unchecked((short)0x8001)));
        Assert.False(PcSafety.IsShiftKeyStateDown(0));
        Assert.False(PcSafety.IsShiftKeyStateDown(1));
    }

    [Fact]
    public void Tray_only_start_when_no_home_safe_or_shift()
    {
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: true, safeCli: false, shiftHeld: false));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: true, shiftHeld: false));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: false, shiftHeld: true));
        Assert.False(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: false, shiftHeld: false));
        Assert.Equal("--no-home", PcSafety.TrayOnlyStartReason(true, true, true));
        Assert.Equal("--safe", PcSafety.TrayOnlyStartReason(false, true, true));
        Assert.Equal("Shift", PcSafety.TrayOnlyStartReason(false, false, true));
        Assert.Equal("", PcSafety.TrayOnlyStartReason(false, false, false));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_safe_mode_is_added()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
    }

    [Fact]
    public void Lock_overlay_raises_topmost_only_on_first_show()
    {
        Assert.True(PcSafety.ShouldRaiseLockOverlayTopmost(overlayAlreadyVisible: false));
        Assert.False(PcSafety.ShouldRaiseLockOverlayTopmost(overlayAlreadyVisible: true));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_topmost_is_raised_once()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
        Assert.True(PcSafety.IsEmergencyExitHotkey(PcSafety.EmergencyExitModifiers, PcSafety.VkQ));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: true, shiftHeld: false));
        Assert.True(HangWatchdogPolicy.HangTimeoutMs >= 10_000);
    }
}

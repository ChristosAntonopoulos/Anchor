using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class FocusTimerPolicyTests
{
    [Fact]
    public void Reads_positive_defaultMinutes_from_focusSession_only()
    {
        using var config = JsonDocument.Parse("""
            { "focusSession": { "enabled": false, "defaultMinutes": 25 } }
            """);

        Assert.True(FocusTimerPolicy.TryReadDefaultMinutes(config.RootElement, configOk: true, out var minutes));
        Assert.Equal(25, minutes);
        Assert.True(FocusTimerPolicy.TryStartSeconds(config.RootElement, configOk: true, out var seconds));
        Assert.Equal(25 * 60, seconds);
    }

    [Fact]
    public void Does_not_invent_a_duration_when_config_is_unreachable()
    {
        Assert.False(FocusTimerPolicy.TryReadDefaultMinutes(config: null, configOk: false, out var minutes));
        Assert.Equal(0, minutes);
        Assert.False(FocusTimerPolicy.TryStartSeconds(config: null, configOk: false, out var seconds));
        Assert.Equal(0, seconds);
    }

    [Fact]
    public void Does_not_invent_a_duration_when_defaultMinutes_is_missing_or_not_positive()
    {
        using var missing = JsonDocument.Parse("""{ "focusSession": { "enabled": true } }""");
        using var zero = JsonDocument.Parse("""{ "focusSession": { "defaultMinutes": 0 } }""");
        using var negative = JsonDocument.Parse("""{ "focusSession": { "defaultMinutes": -5 } }""");
        using var noSession = JsonDocument.Parse("""{ "other": { "defaultMinutes": 30 } }""");

        Assert.False(FocusTimerPolicy.TryReadDefaultMinutes(missing.RootElement, configOk: true, out _));
        Assert.False(FocusTimerPolicy.TryReadDefaultMinutes(zero.RootElement, configOk: true, out _));
        Assert.False(FocusTimerPolicy.TryReadDefaultMinutes(negative.RootElement, configOk: true, out _));
        Assert.False(FocusTimerPolicy.TryReadDefaultMinutes(noSession.RootElement, configOk: true, out _));
    }

    [Fact]
    public void Positive_minutes_convert_to_seconds_without_a_fallback()
    {
        Assert.True(FocusTimerPolicy.TryDurationSeconds(1, out var one));
        Assert.Equal(60, one);
        Assert.False(FocusTimerPolicy.TryDurationSeconds(0, out _));
        Assert.False(FocusTimerPolicy.TryDurationSeconds(-1, out _));
        Assert.False(FocusTimerPolicy.TryDurationSeconds(int.MaxValue, out _));
    }

    [Fact]
    public void Safe_mode_shift_or_cli_does_not_offer_or_start()
    {
        Assert.True(FocusTimerPolicy.IsSafeMode(safeCli: true, shiftHeldAtStart: false));
        Assert.True(FocusTimerPolicy.IsSafeMode(safeCli: false, shiftHeldAtStart: true));
        Assert.False(FocusTimerPolicy.MayOffer(safeCli: true, shiftHeldAtStart: false));
        Assert.False(FocusTimerPolicy.MayOffer(safeCli: false, shiftHeldAtStart: true));
        Assert.False(FocusTimerPolicy.MayStart(safeCli: true, shiftHeldAtStart: false));
        Assert.False(FocusTimerPolicy.MayStart(safeCli: false, shiftHeldAtStart: true));
        Assert.True(FocusTimerPolicy.MayOffer(safeCli: false, shiftHeldAtStart: false));
        Assert.True(FocusTimerPolicy.MayStart(safeCli: false, shiftHeldAtStart: false));
    }

    [Fact]
    public void No_home_is_not_safe_mode_for_the_focus_timer()
    {
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: true, safeCli: false, shiftHeld: false));
        Assert.True(FocusTimerPolicy.MayOffer(safeCli: false, shiftHeldAtStart: false));
    }

    [Fact]
    public void Countdown_ticks_to_zero_and_early_stop_just_ends()
    {
        Assert.Equal(59, FocusTimerPolicy.TickRemaining(60));
        Assert.Equal(0, FocusTimerPolicy.TickRemaining(1));
        Assert.Equal(0, FocusTimerPolicy.TickRemaining(0));
        Assert.True(FocusTimerPolicy.IsComplete(0));
        Assert.False(FocusTimerPolicy.IsComplete(1));
        Assert.True(FocusTimerPolicy.ShouldShowCompleteBalloon(completedNaturally: true, alreadyShown: false));
        Assert.False(FocusTimerPolicy.ShouldShowCompleteBalloon(completedNaturally: false, alreadyShown: false));
        Assert.False(FocusTimerPolicy.ShouldShowCompleteBalloon(completedNaturally: true, alreadyShown: true));
    }

    [Fact]
    public void Remaining_time_formats_for_the_window_and_tray()
    {
        Assert.Equal("25:00", FocusTimerPolicy.FormatRemaining(25 * 60));
        Assert.Equal("00:05", FocusTimerPolicy.FormatRemaining(5));
        Assert.Equal("1:01:01", FocusTimerPolicy.FormatRemaining(3661));
        Assert.Equal("25:00", FocusTimerPolicy.WindowRemainingText(1500));

        var idle = FocusTimerPolicy.TrayText("Anchor [ok] score —", remainingSeconds: 0, running: false);
        Assert.Equal("Anchor [ok] score —", idle);

        var running = FocusTimerPolicy.TrayText("Anchor [ok] score —", remainingSeconds: 90, running: true);
        Assert.StartsWith("Focus 01:30 · ", running);
        Assert.True(running.Length <= FocusTimerPolicy.TrayTextMax);
    }

    [Fact]
    public void Esc_AltF4_or_close_control_dismiss_immediately()
    {
        Assert.True(FocusTimerPolicy.IsDismissKey("Escape"));
        Assert.True(FocusTimerPolicy.IsDismissKey("Esc"));
        Assert.False(FocusTimerPolicy.IsDismissKey("Enter"));
        Assert.True(FocusTimerPolicy.IsDismissRequest("Escape", altF4: false, closeControl: false));
        Assert.True(FocusTimerPolicy.IsDismissRequest(null, altF4: true, closeControl: false));
        Assert.True(FocusTimerPolicy.IsDismissRequest(null, altF4: false, closeControl: true));
        Assert.False(FocusTimerPolicy.IsDismissRequest("Enter", altF4: false, closeControl: false));
        Assert.Equal("Close/Stop", FocusTimerPolicy.CloseButtonText);
        Assert.Equal("Start focus timer", FocusTimerPolicy.StartMenuText);
    }

    [Fact]
    public void Timer_stays_a_small_normal_window_and_never_locks()
    {
        Assert.False(FocusTimerPolicy.AllowTopmost);
        Assert.False(FocusTimerPolicy.AllowFullscreen);
        Assert.False(FocusTimerPolicy.AllowOverlay);
        Assert.False(FocusTimerPolicy.AllowFocusSteal);
        Assert.False(FocusTimerPolicy.AllowInputBlock);
        Assert.False(FocusTimerPolicy.AllowKeyboardHook);
        Assert.False(FocusTimerPolicy.AllowMouseHook);
        Assert.False(FocusTimerPolicy.AllowLock);
        Assert.False(FocusTimerPolicy.AllowBlockingDialog);
        Assert.False(FocusTimerPolicy.CallFocusStart);
        Assert.False(FocusTimerPolicy.CallFocusEnd);
        Assert.False(FocusTimerPolicy.CallFocusFail);
        Assert.False(FocusTimerPolicy.CreateLock);
        Assert.False(FocusTimerPolicy.ClearLock);
        Assert.Equal("phone-lock/config", FocusTimerPolicy.ConfigPath);
        Assert.Equal("Focus time is up.", FocusTimerPolicy.BalloonText);
    }

    [Fact]
    public void Failed_start_uses_a_tray_balloon_and_never_invents_a_duration()
    {
        Assert.Equal("Can't reach Anchor", FocusTimerPolicy.UnreachableNote);
        Assert.Equal("No focus duration in phone-lock config", FocusTimerPolicy.MissingDurationNote);
        Assert.Equal(FocusTimerPolicy.UnreachableNote, FocusTimerPolicy.StartFailureText(configOk: false));
        Assert.Equal(FocusTimerPolicy.MissingDurationNote, FocusTimerPolicy.StartFailureText(configOk: true));
        Assert.False(FocusTimerPolicy.TryStartSeconds(config: null, configOk: false, out var seconds));
        Assert.Equal(0, seconds);

        Assert.True(FocusTimerPolicy.ShouldShowStartFailedBalloon(startFailed: true, cancelledOrDisposed: false));
        Assert.False(FocusTimerPolicy.ShouldShowStartFailedBalloon(startFailed: true, cancelledOrDisposed: true));
        Assert.False(FocusTimerPolicy.ShouldShowStartFailedBalloon(startFailed: false, cancelledOrDisposed: false));
        Assert.False(FocusTimerPolicy.AllowBlockingDialog);
        Assert.False(FocusTimerPolicy.AllowTopmost);
        Assert.False(FocusTimerPolicy.AllowOverlay);
        Assert.False(FocusTimerPolicy.AllowLock);
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_focus_timer_is_added()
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

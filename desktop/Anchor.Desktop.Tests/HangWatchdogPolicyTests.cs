using Anchor.Desktop;
using Xunit;

namespace Anchor.Desktop.Tests;

public class HangWatchdogPolicyTests
{
    private static readonly long Now = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc).Ticks;

    [Fact]
    public void Fresh_heartbeat_is_not_hung()
    {
        var beat = Now - TimeSpan.FromSeconds(1).Ticks;
        Assert.False(HangWatchdogPolicy.IsHung(beat, Now));
        Assert.False(HangWatchdogPolicy.ShouldRecover(beat, Now - TimeSpan.FromSeconds(2).Ticks, Now));
    }

    [Fact]
    public void Stale_heartbeat_is_a_hang()
    {
        var beat = Now - TimeSpan.FromMilliseconds(HangWatchdogPolicy.HangTimeoutMs).Ticks;
        Assert.True(HangWatchdogPolicy.IsHung(beat, Now));
        Assert.True(HangWatchdogPolicy.ShouldRecover(
            beat,
            Now - TimeSpan.FromMilliseconds(HangWatchdogPolicy.CheckIntervalMs).Ticks,
            Now));
    }

    [Fact]
    public void Unstarted_heartbeat_is_not_a_hang()
    {
        Assert.False(HangWatchdogPolicy.IsHung(0, Now));
        Assert.False(HangWatchdogPolicy.ShouldRecover(0, 0, Now));
    }

    [Fact]
    public void Sleep_resume_gap_is_not_treated_as_a_hang()
    {
        var staleBeat = Now - TimeSpan.FromMinutes(5).Ticks;
        var delayedLoop = Now - TimeSpan.FromMinutes(5).Ticks;
        Assert.True(HangWatchdogPolicy.IsWatchdogLoopDelayed(delayedLoop, Now));
        Assert.False(HangWatchdogPolicy.ShouldRecover(staleBeat, delayedLoop, Now));
    }

    [Fact]
    public void Hang_timeout_is_longer_than_the_one_second_ui_timer()
    {
        Assert.True(HangWatchdogPolicy.HangTimeoutMs >= 10_000);
        Assert.True(HangWatchdogPolicy.CheckIntervalMs >= 1_000);
        Assert.True(HangWatchdogPolicy.SuspendGapMs > HangWatchdogPolicy.CheckIntervalMs);
        Assert.True(HangWatchdogPolicy.SuspendGapMs < HangWatchdogPolicy.HangTimeoutMs);
    }

    [Fact]
    public void Recovery_may_act_only_on_this_process()
    {
        Assert.True(HangWatchdogPolicy.MayActOnProcess(42, 42));
        Assert.False(HangWatchdogPolicy.MayActOnProcess(7, 42));
        Assert.False(HangWatchdogPolicy.MayActOnProcess(42, 0));
        Assert.False(HangWatchdogPolicy.MayActOnProcess(0, 0));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_hang_watchdog_is_added()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
    }
}

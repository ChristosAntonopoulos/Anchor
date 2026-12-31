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
}

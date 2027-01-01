using Anchor.Desktop;
using Xunit;

namespace Anchor.Desktop.Tests;

public class DesktopScrollBarThemeTests
{
    [Fact]
    public void Scrollbar_colors_match_desktop_dark_theme()
    {
        Assert.Equal("#0B0F14", DesktopScrollBarTheme.TrackHex);
        Assert.Equal("#151B24", DesktopScrollBarTheme.TrackSurfaceHex);
        Assert.Equal("#1E2733", DesktopScrollBarTheme.ThumbHex);
        Assert.Equal("#8B98A8", DesktopScrollBarTheme.ThumbHoverHex);
        Assert.Equal(8, DesktopScrollBarTheme.ThinWidth);

        Assert.Equal((0x0B, 0x0F, 0x14), DesktopScrollBarTheme.TrackRgb);
        Assert.Equal((0x15, 0x1B, 0x24), DesktopScrollBarTheme.TrackSurfaceRgb);
        Assert.Equal((0x1E, 0x27, 0x33), DesktopScrollBarTheme.ThumbRgb);
        Assert.Equal((0x8B, 0x98, 0xA8), DesktopScrollBarTheme.ThumbHoverRgb);
        Assert.NotEqual(DesktopScrollBarTheme.TrackRgb, DesktopScrollBarTheme.ThumbRgb);
    }

    [Fact]
    public void Track_and_thumb_stay_dark_and_thumb_reads_on_track()
    {
        Assert.True(DesktopScrollBarTheme.IsDark(DesktopScrollBarTheme.TrackRgb));
        Assert.True(DesktopScrollBarTheme.IsDark(DesktopScrollBarTheme.TrackSurfaceRgb));
        Assert.True(DesktopScrollBarTheme.IsDark(DesktopScrollBarTheme.ThumbRgb));
        Assert.True(DesktopScrollBarTheme.TrackStaysDark());
        Assert.True(DesktopScrollBarTheme.ThumbVisibleOnTrack());
        Assert.False(DesktopScrollBarTheme.IsLight(DesktopScrollBarTheme.TrackRgb));
        Assert.False(DesktopScrollBarTheme.IsLight(DesktopScrollBarTheme.ThumbRgb));
        Assert.False(DesktopScrollBarTheme.IsLight(DesktopScrollBarTheme.ThumbHoverRgb));
        Assert.True(DesktopScrollBarTheme.IsThin(DesktopScrollBarTheme.ThinWidth));
        Assert.False(DesktopScrollBarTheme.IsThin(17));
        Assert.False(DesktopScrollBarTheme.IsThin(0));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_dark_scrollbar_style()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
        Assert.True(PcSafety.IsEmergencyExitHotkey(PcSafety.EmergencyExitModifiers, PcSafety.VkQ));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: true, shiftHeld: false));
    }
}

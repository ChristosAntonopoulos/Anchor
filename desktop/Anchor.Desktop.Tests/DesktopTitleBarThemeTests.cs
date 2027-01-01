using Anchor.Desktop;
using Xunit;

namespace Anchor.Desktop.Tests;

public class DesktopTitleBarThemeTests
{
    [Fact]
    public void Dwm_attribute_ids_match_windows_dark_title_bar()
    {
        Assert.Equal(20, DesktopTitleBarTheme.DwmwaUseImmersiveDarkMode);
        Assert.Equal(19, DesktopTitleBarTheme.DwmwaUseImmersiveDarkModeBefore20H1);
        Assert.Equal(35, DesktopTitleBarTheme.DwmwaCaptionColor);
        Assert.Equal(36, DesktopTitleBarTheme.DwmwaTextColor);
        Assert.Equal(1, DesktopTitleBarTheme.ImmersiveDarkModeOn);
        Assert.Equal(4, DesktopTitleBarTheme.AttributeValueBytes);
    }

    [Fact]
    public void Caption_and_text_colors_match_desktop_dark_theme()
    {
        Assert.Equal("#0B0F14", DesktopTitleBarTheme.CaptionHex);
        Assert.Equal("#E8EEF7", DesktopTitleBarTheme.TextHex);
        Assert.Equal((0x0B, 0x0F, 0x14), DesktopTitleBarTheme.CaptionRgb);
        Assert.Equal((0xE8, 0xEE, 0xF7), DesktopTitleBarTheme.TextRgb);
        Assert.Equal(0x00140F0B, DesktopTitleBarTheme.CaptionColorRef);
        Assert.Equal(0x00F7EEE8, DesktopTitleBarTheme.TextColorRef);
        Assert.NotEqual(DesktopTitleBarTheme.CaptionRgb, DesktopTitleBarTheme.TextRgb);
    }

    [Fact]
    public void Supported_windows_are_existing_captioned_surfaces_only()
    {
        Assert.Equal(
            new[]
            {
                "ShellWindow",
                "AppLauncherWindow",
                "FocusTimerWindow",
                "QuickAddTaskWindow",
                "OnTrackDialog",
                "PinRenameDialog"
            },
            DesktopTitleBarTheme.SupportedWindows);

        foreach (var name in DesktopTitleBarTheme.SupportedWindows)
        {
            Assert.True(DesktopTitleBarTheme.IsSupportedWindow(name));
            Assert.False(DesktopTitleBarTheme.IsExcludedWindow(name));
        }

        Assert.True(DesktopTitleBarTheme.IsExcludedWindow("OverlayForm"));
        Assert.True(DesktopTitleBarTheme.IsExcludedWindow("HomeLayerWindow"));
        Assert.True(DesktopTitleBarTheme.IsExcludedWindow("MessageBox"));
        Assert.True(DesktopTitleBarTheme.IsExcludedWindow("OpenFileDialog"));
        Assert.False(DesktopTitleBarTheme.IsSupportedWindow("OverlayForm"));
        Assert.False(DesktopTitleBarTheme.IsSupportedWindow("HomeLayerWindow"));
        Assert.False(DesktopTitleBarTheme.IsSupportedWindow("MessageBox"));
        Assert.False(DesktopTitleBarTheme.IsSupportedWindow(null));
    }

    [Fact]
    public void Older_windows_fail_soft_and_chrome_stays_existing()
    {
        Assert.False(DesktopTitleBarTheme.SupportsImmersiveDarkMode(17762));
        Assert.True(DesktopTitleBarTheme.SupportsImmersiveDarkMode(17763));
        Assert.Equal(19, DesktopTitleBarTheme.ImmersiveDarkModeAttribute(18363));
        Assert.Equal(20, DesktopTitleBarTheme.ImmersiveDarkModeAttribute(19041));
        Assert.False(DesktopTitleBarTheme.SupportsCaptionColors(19045));
        Assert.True(DesktopTitleBarTheme.SupportsCaptionColors(22000));
        Assert.True(DesktopTitleBarTheme.StaysOnExistingChrome());
        Assert.False(DesktopTitleBarTheme.ChangeWindowStyle);
        Assert.False(DesktopTitleBarTheme.UseCustomChrome);
        Assert.False(DesktopTitleBarTheme.PollOrAnimate);
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_dark_title_bars()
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

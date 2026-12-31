using Anchor.Desktop.Launcher;
using Xunit;

namespace Anchor.Desktop.Tests;

public class PinDockMenuThemeTests
{
    [Fact]
    public void Pin_dock_menu_colors_match_desktop_dark_theme()
    {
        Assert.Equal("#151B24", PinDockMenuTheme.SurfaceHex);
        Assert.Equal("#1E2733", PinDockMenuTheme.BorderHex);
        Assert.Equal("#E8EEF7", PinDockMenuTheme.TextHex);
        Assert.Equal("#8B98A8", PinDockMenuTheme.MutedHex);
        Assert.Equal("#1A222C", PinDockMenuTheme.HoverHex);

        Assert.Equal((0x15, 0x1B, 0x24), PinDockMenuTheme.SurfaceRgb);
        Assert.Equal((0x1E, 0x27, 0x33), PinDockMenuTheme.BorderRgb);
        Assert.Equal((0xE8, 0xEE, 0xF7), PinDockMenuTheme.TextRgb);
        Assert.Equal((0x8B, 0x98, 0xA8), PinDockMenuTheme.MutedRgb);
        Assert.Equal((0x1A, 0x22, 0x2C), PinDockMenuTheme.HoverRgb);
        Assert.NotEqual(PinDockMenuTheme.SurfaceRgb, PinDockMenuTheme.HoverRgb);
    }

    [Fact]
    public void Pin_dock_menu_labels_use_segoe_ui()
    {
        Assert.Equal("Segoe UI", PinDockMenuTheme.LabelFontName);
        Assert.False(PinDockMenuTheme.IsIconFontName(PinDockMenuTheme.LabelFontName));
        Assert.True(PinDockMenuTheme.IsIconFontName("Segoe Fluent Icons"));
        Assert.True(PinDockMenuTheme.IsIconFontName("Segoe MDL2 Assets"));
    }

    [Fact]
    public void Pin_dock_menu_labels_keep_every_action_readable()
    {
        Assert.Equal("+  Browse…", PinDockMenuTheme.ItemLabel("+", "Browse…"));
        Assert.Equal("*  Pin current app", PinDockMenuTheme.ItemLabel("*", "Pin current app"));
        Assert.Equal(">  Open", PinDockMenuTheme.ItemLabel(">", "Open"));
        Assert.Equal("…  Open file location", PinDockMenuTheme.ItemLabel("…", "Open file location"));
        Assert.Equal("#  Rename", PinDockMenuTheme.ItemLabel("#", "Rename"));
        Assert.Equal("?  Locate…", PinDockMenuTheme.ItemLabel("?", "Locate…"));
        Assert.Equal("<  Move left", PinDockMenuTheme.ItemLabel("<", "Move left"));
        Assert.Equal(">  Move right", PinDockMenuTheme.ItemLabel(">", "Move right"));
        Assert.Equal("x  Unpin", PinDockMenuTheme.ItemLabel("x", "Unpin"));

        Assert.DoesNotContain('\uE8E5', PinDockMenuTheme.ItemLabel("+", "Browse…"));
        Assert.DoesNotContain('\uE718', PinDockMenuTheme.ItemLabel("*", "Pin current app"));
        Assert.DoesNotContain('\uE74D', PinDockMenuTheme.ItemLabel("x", "Unpin"));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_pin_dock_menu_theme()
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

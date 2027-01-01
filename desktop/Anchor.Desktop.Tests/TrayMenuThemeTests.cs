using Anchor.Desktop;
using Xunit;

namespace Anchor.Desktop.Tests;

public class TrayMenuThemeTests
{
    [Fact]
    public void Tray_menu_colors_match_desktop_dark_theme()
    {
        Assert.Equal("#151B24", TrayMenuTheme.SurfaceHex);
        Assert.Equal("#1E2733", TrayMenuTheme.BorderHex);
        Assert.Equal("#E8EEF7", TrayMenuTheme.TextHex);
        Assert.Equal("#8B98A8", TrayMenuTheme.MutedHex);
        Assert.Equal("#1A222C", TrayMenuTheme.HoverHex);

        Assert.Equal((0x15, 0x1B, 0x24), TrayMenuTheme.SurfaceRgb);
        Assert.Equal((0x1E, 0x27, 0x33), TrayMenuTheme.BorderRgb);
        Assert.Equal((0xE8, 0xEE, 0xF7), TrayMenuTheme.TextRgb);
        Assert.Equal((0x8B, 0x98, 0xA8), TrayMenuTheme.MutedRgb);
        Assert.Equal((0x1A, 0x22, 0x2C), TrayMenuTheme.HoverRgb);
        Assert.NotEqual(TrayMenuTheme.SurfaceRgb, TrayMenuTheme.HoverRgb);
        Assert.Equal(TrayMenuTheme.MutedRgb, TrayMenuTheme.SeparatorRgb);
    }

    [Fact]
    public void Checked_tray_items_use_a_visible_check_mark()
    {
        Assert.Equal(TrayMenuTheme.TextRgb, TrayMenuTheme.CheckMarkRgb);
        Assert.True(TrayMenuTheme.CheckMarkVisibleOnSurface());
        Assert.NotEqual(TrayMenuTheme.SurfaceRgb, TrayMenuTheme.CheckMarkRgb);
        Assert.NotEqual(TrayMenuTheme.HoverRgb, TrayMenuTheme.CheckMarkRgb);
    }

    [Fact]
    public void Tray_menu_labels_stay_on_segoe_ui()
    {
        Assert.Equal("Segoe UI", TrayMenuTheme.LabelFontName);
        Assert.Equal(TrayMenuFonts.LabelFontName, TrayMenuTheme.LabelFontName);
        Assert.False(TrayMenuTheme.IsIconFontName(TrayMenuTheme.LabelFontName));
        Assert.False(TrayMenuFonts.IsIconFontName(TrayMenuFonts.LabelFontName));
        Assert.True(TrayMenuTheme.IsIconFontName("Segoe Fluent Icons"));
        Assert.True(TrayMenuTheme.IsIconFontName("Segoe MDL2 Assets"));
    }

    [Fact]
    public void Tray_menu_keeps_exit_and_checked_actions_readable()
    {
        var exit = TrayMenuFonts.ItemText("⏻", "Exit  (Ctrl+Alt+Shift+Q)");
        Assert.Contains("Exit", exit, StringComparison.Ordinal);
        Assert.Contains("Ctrl+Alt+Shift+Q", exit, StringComparison.Ordinal);
        Assert.StartsWith("⏻  Exit", exit, StringComparison.Ordinal);
        Assert.DoesNotContain('\uE7E8', exit);

        Assert.Equal("⚙  Start with Windows", TrayMenuFonts.ItemText("⚙", "Start with Windows"));
        Assert.Equal("🔒  Enforce PC lock", TrayMenuFonts.ItemText("🔒", "Enforce PC lock"));
        Assert.Equal("⌂  Show home", TrayMenuFonts.ItemText("⌂", "Show home"));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_tray_menu_theme()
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

using Anchor.Desktop;
using Xunit;

namespace Anchor.Desktop.Tests;

public class TrayMenuFontsTests
{
    [Fact]
    public void Tray_menu_label_font_is_segoe_ui()
    {
        Assert.Equal("Segoe UI", TrayMenuFonts.LabelFontName);
        Assert.False(TrayMenuFonts.IsIconFontName(TrayMenuFonts.LabelFontName));
    }

    [Theory]
    [InlineData("Segoe Fluent Icons")]
    [InlineData("Segoe MDL2 Assets")]
    public void Icon_fonts_are_not_used_for_whole_tray_menu(string iconFont)
    {
        Assert.True(TrayMenuFonts.IsIconFontName(iconFont));
        Assert.NotEqual(TrayMenuFonts.LabelFontName, iconFont);
    }

    [Fact]
    public void Tray_item_text_keeps_exit_and_other_labels_readable()
    {
        Assert.Equal("⌂  Show home", TrayMenuFonts.ItemText("⌂", "Show home"));
        Assert.Equal("▣  Show Anchor", TrayMenuFonts.ItemText("▣", "Show Anchor"));

        var exit = TrayMenuFonts.ItemText("⏻", "Exit  (Ctrl+Alt+Shift+Q)");
        Assert.Contains("Exit", exit, StringComparison.Ordinal);
        Assert.StartsWith("⏻  Exit", exit, StringComparison.Ordinal);
        Assert.DoesNotContain('\uE7E8', exit);
    }
}

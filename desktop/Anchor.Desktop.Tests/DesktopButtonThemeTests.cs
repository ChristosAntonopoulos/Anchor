using Anchor.Desktop;
using Xunit;

namespace Anchor.Desktop.Tests;

public class DesktopButtonThemeTests
{
    [Fact]
    public void Button_colors_match_desktop_dark_theme()
    {
        Assert.Equal("#151B24", DesktopButtonTheme.SurfaceHex);
        Assert.Equal("#1E2733", DesktopButtonTheme.BorderHex);
        Assert.Equal("#E8EEF7", DesktopButtonTheme.TextHex);
        Assert.Equal("#8B98A8", DesktopButtonTheme.MutedHex);
        Assert.Equal("#1A222C", DesktopButtonTheme.HoverHex);
        Assert.Equal("#121820", DesktopButtonTheme.PressedHex);
        Assert.Equal("#8B98A8", DesktopButtonTheme.FocusHex);

        Assert.Equal((0x15, 0x1B, 0x24), DesktopButtonTheme.SurfaceRgb);
        Assert.Equal((0x1E, 0x27, 0x33), DesktopButtonTheme.BorderRgb);
        Assert.Equal((0xE8, 0xEE, 0xF7), DesktopButtonTheme.TextRgb);
        Assert.Equal((0x8B, 0x98, 0xA8), DesktopButtonTheme.MutedRgb);
        Assert.Equal((0x1A, 0x22, 0x2C), DesktopButtonTheme.HoverRgb);
        Assert.Equal((0x12, 0x18, 0x20), DesktopButtonTheme.PressedRgb);
        Assert.Equal(DesktopButtonTheme.MutedRgb, DesktopButtonTheme.FocusRgb);
        Assert.NotEqual(DesktopButtonTheme.SurfaceRgb, DesktopButtonTheme.HoverRgb);
    }

    [Fact]
    public void Hover_pressed_and_focus_stay_dark_theme()
    {
        Assert.True(DesktopButtonTheme.IsDark(DesktopButtonTheme.SurfaceRgb));
        Assert.True(DesktopButtonTheme.IsDark(DesktopButtonTheme.BorderRgb));
        Assert.True(DesktopButtonTheme.IsDark(DesktopButtonTheme.HoverRgb));
        Assert.True(DesktopButtonTheme.IsDark(DesktopButtonTheme.PressedRgb));
        Assert.True(DesktopButtonTheme.HoverAndPressedStayDark());
        Assert.True(DesktopButtonTheme.FocusCueVisibleOnSurface());
        Assert.False(DesktopButtonTheme.IsLight(DesktopButtonTheme.FocusRgb));
        Assert.False(DesktopButtonTheme.IsLight(DesktopButtonTheme.HoverRgb));
        Assert.False(DesktopButtonTheme.IsLight(DesktopButtonTheme.PressedRgb));
        Assert.False(DesktopButtonTheme.IsDark(DesktopButtonTheme.TextRgb));
    }

    [Fact]
    public void Quick_add_category_selected_colors_stay_distinct()
    {
        Assert.Equal("#1E3A2F", DesktopButtonTheme.CategorySelectedSurfaceHex);
        Assert.Equal("#6BCB8B", DesktopButtonTheme.CategorySelectedTextHex);
        Assert.Equal((0x1E, 0x3A, 0x2F), DesktopButtonTheme.CategorySelectedSurfaceRgb);
        Assert.Equal((0x6B, 0xCB, 0x8B), DesktopButtonTheme.CategorySelectedTextRgb);
        Assert.True(DesktopButtonTheme.CategorySelectedReadsDistinct());
        Assert.NotEqual(DesktopButtonTheme.SurfaceRgb, DesktopButtonTheme.CategorySelectedSurfaceRgb);
        Assert.NotEqual(DesktopButtonTheme.TextRgb, DesktopButtonTheme.CategorySelectedTextRgb);
        Assert.True(DesktopButtonTheme.IsDark(DesktopButtonTheme.CategorySelectedSurfaceRgb));
    }

    [Fact]
    public void Template_binds_content_alignment_to_templated_parent()
    {
        Assert.True(DesktopButtonTheme.TemplateBindsContentAlignment);
        Assert.Equal("HorizontalContentAlignment", DesktopButtonTheme.ContentHorizontalAlignmentBinding);
        Assert.Equal("VerticalContentAlignment", DesktopButtonTheme.ContentVerticalAlignmentBinding);
        Assert.Equal("Center", DesktopButtonTheme.DefaultHorizontalContentAlignment);
        Assert.Equal("Center", DesktopButtonTheme.DefaultVerticalContentAlignment);
        Assert.Equal("Left", DesktopButtonTheme.PinRowHorizontalContentAlignment);
        Assert.True(DesktopButtonTheme.ContentAlignmentFollowsTemplatedParent());

        var chrome = ReadDesktopSource("DesktopButtonChrome.cs");
        Assert.Contains("TemplateBindingExtension(Control.HorizontalContentAlignmentProperty)", chrome);
        Assert.Contains("TemplateBindingExtension(Control.VerticalContentAlignmentProperty)", chrome);
        Assert.DoesNotContain("HorizontalAlignment.Center", chrome);
        Assert.DoesNotContain("VerticalAlignment.Center", chrome);
        Assert.DoesNotContain("HorizontalAlignment.Left", chrome);
        Assert.DoesNotContain("VerticalAlignment.Left", chrome);

        var launcher = ReadDesktopSource(Path.Combine("Host", "AppLauncherWindow.cs"));
        Assert.Contains("HorizontalContentAlignment = HorizontalAlignment.Left", launcher);
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_dark_button_style()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
        Assert.True(PcSafety.IsEmergencyExitHotkey(PcSafety.EmergencyExitModifiers, PcSafety.VkQ));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: true, shiftHeld: false));
    }

    private static string ReadDesktopSource(string relativePath)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "desktop", "Anchor.Desktop", relativePath);
            if (File.Exists(candidate))
                return File.ReadAllText(candidate);

            candidate = Path.Combine(dir.FullName, "Anchor.Desktop", relativePath);
            if (File.Exists(candidate))
                return File.ReadAllText(candidate);

            dir = dir.Parent;
        }

        throw new FileNotFoundException("Desktop source not found for UI-free template check.", relativePath);
    }
}

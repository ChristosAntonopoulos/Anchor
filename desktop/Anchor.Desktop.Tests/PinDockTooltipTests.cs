using Anchor.Desktop.Launcher;
using Xunit;

namespace Anchor.Desktop.Tests;

public class PinDockTooltipTests
{
    [Fact]
    public void Truncated_labels_tooltip_full_pin_label()
    {
        const string full = "Visual Studio Code";
        Assert.True(full.Length > PinDockTooltipPolicy.TruncateAfter);
        Assert.Equal("Visual Stu…", PinDockTooltipPolicy.DisplayLabel("vscode", full, missing: false));
        Assert.Equal(full, PinDockTooltipPolicy.TooltipText("vscode", full, missing: false));
        Assert.True(PinDockTooltipPolicy.NeedsTooltip("vscode", full, missing: false));
    }

    [Fact]
    public void Short_labels_need_no_tooltip()
    {
        Assert.Equal("Chrome", PinDockTooltipPolicy.DisplayLabel("chrome", "Chrome", missing: false));
        Assert.Null(PinDockTooltipPolicy.TooltipText("chrome", "Chrome", missing: false));
        Assert.False(PinDockTooltipPolicy.NeedsTooltip("chrome", "Chrome", missing: false));

        const string ten = "1234567890";
        Assert.Equal(10, ten.Length);
        Assert.Equal(ten, PinDockTooltipPolicy.DisplayLabel("pin", ten, missing: false));
        Assert.Null(PinDockTooltipPolicy.TooltipText("pin", ten, missing: false));
    }

    [Fact]
    public void Missing_chrome_tooltip_uses_displayed_text_not_an_invented_name()
    {
        Assert.Equal(
            "Chrome (not found)",
            PinDockTooltipPolicy.DisplayLabel("chrome", "Chrome", missing: true));
        Assert.Equal(
            "Chrome (not found)",
            PinDockTooltipPolicy.TooltipText("chrome", "Chrome", missing: true));
        Assert.Equal(
            "Chrome (not found)",
            PinDockTooltipPolicy.TooltipText("chrome", "Google Chrome", missing: true));
        Assert.DoesNotContain("Google", PinDockTooltipPolicy.TooltipText("chrome", "Chrome", missing: true));
    }

    [Fact]
    public void Missing_non_chrome_truncated_label_uses_full_pin_label()
    {
        const string full = "Spotify Desktop";
        Assert.Equal("Spotify De…", PinDockTooltipPolicy.DisplayLabel("spotify", full, missing: true));
        Assert.Equal(full, PinDockTooltipPolicy.TooltipText("spotify", full, missing: true));
    }

    [Fact]
    public void Tooltip_theme_tokens_match_desktop_dark_theme()
    {
        Assert.Equal("#151B24", PinDockTooltipPolicy.SurfaceHex);
        Assert.Equal("#0B0F14", PinDockTooltipPolicy.FormSurfaceHex);
        Assert.Equal("#E8EEF7", PinDockTooltipPolicy.TextHex);
        Assert.Equal("#1E2733", PinDockTooltipPolicy.BorderHex);
        Assert.Equal("Segoe UI", PinDockTooltipPolicy.LabelFontName);

        Assert.Equal((0x15, 0x1B, 0x24), PinDockTooltipPolicy.SurfaceRgb);
        Assert.Equal((0x0B, 0x0F, 0x14), PinDockTooltipPolicy.FormSurfaceRgb);
        Assert.Equal((0xE8, 0xEE, 0xF7), PinDockTooltipPolicy.TextRgb);
        Assert.Equal((0x1E, 0x27, 0x33), PinDockTooltipPolicy.BorderRgb);
        Assert.True(PinDockTooltipPolicy.ThemeIsDark());
    }

    [Fact]
    public void Tooltip_is_normal_hover_only()
    {
        Assert.True(PinDockTooltipPolicy.NormalHoverTooltipOnly());
        Assert.False(PinDockTooltipPolicy.UsesOverlayForm);
        Assert.False(PinDockTooltipPolicy.UsesTopMost);
        Assert.False(PinDockTooltipPolicy.StaysOpenAfterPointerLeave);

        var dock = ReadDesktopSource(Path.Combine("Launcher", "PinDockControl.cs"));
        Assert.Contains("PinDockTooltipPolicy.TooltipText", dock);
        Assert.Contains("CreatePinTooltip", dock);
        Assert.Contains("panel.ToolTip", dock);
        Assert.Contains("System.Windows.Controls.ToolTip", dock);
        Assert.DoesNotContain("StaysOpen = true", dock);
        Assert.DoesNotContain("tip.IsOpen", dock);
        Assert.DoesNotContain("OverlayForm", dock);
        Assert.Contains("Width = 72", dock);
        Assert.Contains("pin.Label[..10]", dock);

        var addBtn = dock;
        Assert.Contains("ToolTip = \"Add pin\"", addBtn);
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_pin_dock_tooltips()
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

        throw new FileNotFoundException("Desktop source not found for UI-free tooltip check.", relativePath);
    }
}

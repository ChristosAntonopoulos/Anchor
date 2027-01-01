using Anchor.Desktop.Launcher;
using Xunit;

namespace Anchor.Desktop.Tests;

public class PinRenameDialogThemeTests
{
    [Fact]
    public void Rename_dialog_colors_match_desktop_dark_theme()
    {
        Assert.Equal("#0B0F14", PinRenameDialogTheme.FormHex);
        Assert.Equal("#151B24", PinRenameDialogTheme.TextBoxHex);
        Assert.Equal("#151B24", PinRenameDialogTheme.ButtonHex);
        Assert.Equal("#1E2733", PinRenameDialogTheme.BorderHex);
        Assert.Equal("#E8EEF7", PinRenameDialogTheme.TextHex);
        Assert.Equal("#8B98A8", PinRenameDialogTheme.MutedHex);
        Assert.Equal("#1A222C", PinRenameDialogTheme.HoverHex);
        Assert.Equal("#121820", PinRenameDialogTheme.PressedHex);
        Assert.Equal("#8B98A8", PinRenameDialogTheme.FocusHex);

        Assert.Equal((0x0B, 0x0F, 0x14), PinRenameDialogTheme.FormRgb);
        Assert.Equal((0x15, 0x1B, 0x24), PinRenameDialogTheme.TextBoxRgb);
        Assert.Equal((0x15, 0x1B, 0x24), PinRenameDialogTheme.ButtonRgb);
        Assert.Equal((0x1E, 0x27, 0x33), PinRenameDialogTheme.BorderRgb);
        Assert.Equal((0xE8, 0xEE, 0xF7), PinRenameDialogTheme.TextRgb);
        Assert.Equal((0x8B, 0x98, 0xA8), PinRenameDialogTheme.MutedRgb);
        Assert.Equal((0x1A, 0x22, 0x2C), PinRenameDialogTheme.HoverRgb);
        Assert.Equal((0x12, 0x18, 0x20), PinRenameDialogTheme.PressedRgb);
        Assert.Equal(PinRenameDialogTheme.MutedRgb, PinRenameDialogTheme.FocusRgb);
        Assert.NotEqual(PinRenameDialogTheme.ButtonRgb, PinRenameDialogTheme.HoverRgb);
    }

    [Fact]
    public void Hover_pressed_and_focus_stay_dark_theme()
    {
        Assert.True(PinRenameDialogTheme.IsDark(PinRenameDialogTheme.FormRgb));
        Assert.True(PinRenameDialogTheme.IsDark(PinRenameDialogTheme.TextBoxRgb));
        Assert.True(PinRenameDialogTheme.IsDark(PinRenameDialogTheme.ButtonRgb));
        Assert.True(PinRenameDialogTheme.IsDark(PinRenameDialogTheme.BorderRgb));
        Assert.True(PinRenameDialogTheme.IsDark(PinRenameDialogTheme.HoverRgb));
        Assert.True(PinRenameDialogTheme.IsDark(PinRenameDialogTheme.PressedRgb));
        Assert.True(PinRenameDialogTheme.HoverAndPressedStayDark());
        Assert.True(PinRenameDialogTheme.FocusCueVisibleOnSurface());
        Assert.False(PinRenameDialogTheme.IsLight(PinRenameDialogTheme.FocusRgb));
        Assert.False(PinRenameDialogTheme.IsLight(PinRenameDialogTheme.HoverRgb));
        Assert.False(PinRenameDialogTheme.IsLight(PinRenameDialogTheme.PressedRgb));
        Assert.False(PinRenameDialogTheme.IsDark(PinRenameDialogTheme.TextRgb));
    }

    [Fact]
    public void Rename_dialog_keeps_title_labels_and_result_rules()
    {
        Assert.Equal("Rename pin", PinRenameDialogTheme.Title);
        Assert.Equal("OK", PinRenameDialogTheme.OkLabel);
        Assert.Equal("Cancel", PinRenameDialogTheme.CancelLabel);

        Assert.Equal("New name", PinRenameDialogTheme.ResultFromDialog(accepted: true, "New name"));
        Assert.Equal("", PinRenameDialogTheme.ResultFromDialog(accepted: true, ""));
        Assert.Null(PinRenameDialogTheme.ResultFromDialog(accepted: false, "New name"));
        Assert.Null(PinRenameDialogTheme.ResultFromDialog(accepted: false, null));

        Assert.True(PinRenameDialogTheme.IsRejectedName(null));
        Assert.True(PinRenameDialogTheme.IsRejectedName(""));
        Assert.True(PinRenameDialogTheme.IsRejectedName("   "));
        Assert.False(PinRenameDialogTheme.IsRejectedName("Chrome"));
    }

    [Fact]
    public void Rename_dialog_stays_small_self_modal_and_dismissible()
    {
        Assert.False(PinRenameDialogTheme.AllowTopmost);
        Assert.False(PinRenameDialogTheme.AllowFullscreen);
        Assert.False(PinRenameDialogTheme.AllowOverlay);
        Assert.Equal(360, PinRenameDialogTheme.Width);
        Assert.Equal(140, PinRenameDialogTheme.Height);
        Assert.True(PinRenameDialogTheme.StaysSmallAndDismissible());
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_rename_dialog_theme()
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

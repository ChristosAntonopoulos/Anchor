using Anchor.Desktop;
using Xunit;

namespace Anchor.Desktop.Tests;

public class OnTrackDialogThemeTests
{
    [Fact]
    public void On_track_dialog_colors_match_desktop_dark_theme()
    {
        Assert.Equal("#0B0F14", OnTrackDialogTheme.FormHex);
        Assert.Equal("#151B24", OnTrackDialogTheme.SurfaceHex);
        Assert.Equal("#151B24", OnTrackDialogTheme.ButtonHex);
        Assert.Equal("#1E2733", OnTrackDialogTheme.BorderHex);
        Assert.Equal("#E8EEF7", OnTrackDialogTheme.TextHex);
        Assert.Equal("#8B98A8", OnTrackDialogTheme.MutedHex);
        Assert.Equal("#1A222C", OnTrackDialogTheme.HoverHex);
        Assert.Equal("#121820", OnTrackDialogTheme.PressedHex);
        Assert.Equal("#8B98A8", OnTrackDialogTheme.FocusHex);

        Assert.Equal((0x0B, 0x0F, 0x14), OnTrackDialogTheme.FormRgb);
        Assert.Equal((0x15, 0x1B, 0x24), OnTrackDialogTheme.SurfaceRgb);
        Assert.Equal((0x15, 0x1B, 0x24), OnTrackDialogTheme.ButtonRgb);
        Assert.Equal((0x1E, 0x27, 0x33), OnTrackDialogTheme.BorderRgb);
        Assert.Equal((0xE8, 0xEE, 0xF7), OnTrackDialogTheme.TextRgb);
        Assert.Equal((0x8B, 0x98, 0xA8), OnTrackDialogTheme.MutedRgb);
        Assert.Equal((0x1A, 0x22, 0x2C), OnTrackDialogTheme.HoverRgb);
        Assert.Equal((0x12, 0x18, 0x20), OnTrackDialogTheme.PressedRgb);
        Assert.Equal(OnTrackDialogTheme.MutedRgb, OnTrackDialogTheme.FocusRgb);
        Assert.NotEqual(OnTrackDialogTheme.ButtonRgb, OnTrackDialogTheme.HoverRgb);
    }

    [Fact]
    public void Hover_pressed_and_focus_stay_dark_theme()
    {
        Assert.True(OnTrackDialogTheme.IsDark(OnTrackDialogTheme.FormRgb));
        Assert.True(OnTrackDialogTheme.IsDark(OnTrackDialogTheme.SurfaceRgb));
        Assert.True(OnTrackDialogTheme.IsDark(OnTrackDialogTheme.ButtonRgb));
        Assert.True(OnTrackDialogTheme.IsDark(OnTrackDialogTheme.BorderRgb));
        Assert.True(OnTrackDialogTheme.IsDark(OnTrackDialogTheme.HoverRgb));
        Assert.True(OnTrackDialogTheme.IsDark(OnTrackDialogTheme.PressedRgb));
        Assert.True(OnTrackDialogTheme.HoverAndPressedStayDark());
        Assert.True(OnTrackDialogTheme.FocusCueVisibleOnSurface());
        Assert.False(OnTrackDialogTheme.IsLight(OnTrackDialogTheme.FocusRgb));
        Assert.False(OnTrackDialogTheme.IsLight(OnTrackDialogTheme.HoverRgb));
        Assert.False(OnTrackDialogTheme.IsLight(OnTrackDialogTheme.PressedRgb));
        Assert.False(OnTrackDialogTheme.IsDark(OnTrackDialogTheme.TextRgb));
        Assert.False(OnTrackDialogTheme.IsDark(OnTrackDialogTheme.MutedRgb));
    }

    [Fact]
    public void On_track_dialog_keeps_question_title_and_yes_no_mapping()
    {
        Assert.Equal("Anchor — On track", OnTrackDialogTheme.Title);
        Assert.Equal("Are you on track?", OnTrackDialogTheme.Question);
        Assert.Equal("Yes", OnTrackDialogTheme.YesLabel);
        Assert.Equal("No", OnTrackDialogTheme.NoLabel);

        Assert.Equal("yes", OnTrackDialogTheme.AnswerFromDialogResult("Yes"));
        Assert.Equal("no", OnTrackDialogTheme.AnswerFromDialogResult("No"));
        Assert.Equal("no", OnTrackDialogTheme.AnswerFromDialogResult("Cancel"));
        Assert.Equal("no", OnTrackDialogTheme.AnswerFromDialogResult("None"));
        Assert.Equal("no", OnTrackDialogTheme.AnswerFromDialogResult("OK"));
        Assert.Equal("no", OnTrackDialogTheme.AnswerFromDialogResult(null));
        Assert.Equal("no", OnTrackDialogTheme.AnswerFromDialogResult(""));
    }

    [Fact]
    public void On_track_dialog_stays_small_normal_and_dismissible()
    {
        Assert.False(OnTrackDialogTheme.AllowTopmost);
        Assert.False(OnTrackDialogTheme.AllowFullscreen);
        Assert.False(OnTrackDialogTheme.AllowOverlay);
        Assert.False(OnTrackDialogTheme.UseLockOverlayAsOwner);
        Assert.False(OnTrackDialogTheme.PromptOwnerAllowTopmost);
        Assert.Equal(360, OnTrackDialogTheme.Width);
        Assert.Equal(148, OnTrackDialogTheme.Height);
        Assert.True(OnTrackDialogTheme.StaysSmallAndDismissible());
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_on_track_dialog_theme()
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

using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class QuickAddTaskPolicyTests
{
    [Fact]
    public void Categories_are_the_four_task_api_values()
    {
        Assert.Equal(new[] { "work", "leverage", "health", "stability" }, QuickAddTaskPolicy.Categories);
        Assert.True(QuickAddTaskPolicy.IsAllowedCategory("Work"));
        Assert.True(QuickAddTaskPolicy.IsAllowedCategory("leverage"));
        Assert.True(QuickAddTaskPolicy.IsAllowedCategory("health"));
        Assert.True(QuickAddTaskPolicy.IsAllowedCategory("stability"));
        Assert.False(QuickAddTaskPolicy.IsAllowedCategory("personal"));
        Assert.Equal("health", QuickAddTaskPolicy.NormalizeCategory("Health"));
        Assert.Equal("work", QuickAddTaskPolicy.NormalizeCategory("nope"));
    }

    [Fact]
    public void Title_is_trimmed_and_required()
    {
        Assert.True(QuickAddTaskPolicy.TryNormalizeTitle("  Call the bank  ", out var title, out var error));
        Assert.Equal("Call the bank", title);
        Assert.Equal(string.Empty, error);

        Assert.False(QuickAddTaskPolicy.TryNormalizeTitle("   ", out _, out var missing));
        Assert.Equal("Title is required", missing);

        Assert.False(QuickAddTaskPolicy.TryNormalizeTitle(new string('a', 201), out _, out var tooLong));
        Assert.Contains("200", tooLong);
    }

    [Fact]
    public void Body_prefers_today_and_keeps_typed_title()
    {
        var body = QuickAddTaskPolicy.BuildBody("Write the note", "Leverage", QuickAddTaskPolicy.PreferredStatus);
        Assert.Equal("Write the note", body["title"]);
        Assert.Equal("leverage", body["category"]);
        Assert.Equal("today", body["status"]);
    }

    [Fact]
    public void Full_today_is_detected_from_the_api_400_message()
    {
        Assert.True(QuickAddTaskPolicy.IsTodayFullRejection(
            400,
            "Today's focus list is full (5 tasks). Move a task to inbox first."));
        Assert.False(QuickAddTaskPolicy.IsTodayFullRejection(400, "Title is required"));
        Assert.False(QuickAddTaskPolicy.IsTodayFullRejection(500, "Today's focus list is full (5 tasks)."));
        Assert.False(QuickAddTaskPolicy.IsTodayFullRejection(200, "Today's focus list is full (5 tasks)."));
    }

    [Fact]
    public void Envelope_message_is_read_from_api_json_only()
    {
        using var doc = JsonDocument.Parse("""
            { "success": false, "message": "Today's focus list is full (5 tasks). Move a task to inbox first." }
            """);
        Assert.Equal(
            "Today's focus list is full (5 tasks). Move a task to inbox first.",
            QuickAddTaskPolicy.ReadEnvelopeMessage(doc.RootElement));

        using var empty = JsonDocument.Parse("""{ "success": true }""");
        Assert.Null(QuickAddTaskPolicy.ReadEnvelopeMessage(empty.RootElement));
    }

    [Fact]
    public void Inbox_fallback_note_is_short()
    {
        Assert.Equal("Today is full — saved to inbox", QuickAddTaskPolicy.InboxNote);
        Assert.Equal("inbox", QuickAddTaskPolicy.FallbackStatus);
        Assert.Equal("/api/Tasks/today", QuickAddTaskPolicy.TodaySource);
        Assert.Equal("Tasks", QuickAddTaskPolicy.CreatePath);
    }

    [Fact]
    public void Escape_dismisses_and_the_input_is_never_topmost_or_fullscreen()
    {
        Assert.True(QuickAddTaskPolicy.IsDismissKey("Escape"));
        Assert.True(QuickAddTaskPolicy.IsDismissKey("Esc"));
        Assert.False(QuickAddTaskPolicy.IsDismissKey("Enter"));
        Assert.False(QuickAddTaskPolicy.AllowTopmost);
        Assert.False(QuickAddTaskPolicy.AllowFullscreen);
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_quick_add_is_added()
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

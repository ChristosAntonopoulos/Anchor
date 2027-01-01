using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class TaskCheckOffPolicyTests
{
    [Fact]
    public void Parse_keeps_id_and_title_from_today_array()
    {
        using var doc = JsonDocument.Parse("""
            [
              { "id": "task-a", "title": "Write the note", "focusRank": 2, "completed": false },
              { "id": "task-b", "title": "Call the bank", "focusRank": 1, "completed": false },
              { "id": "task-c", "title": "Walk", "focusRank": 3, "completed": false },
              { "id": "task-d", "title": "Fourth", "focusRank": 4, "completed": false }
            ]
            """);

        var items = TodayTop3Parser.Parse(doc.RootElement);
        Assert.Equal(4, items.Count);
        Assert.Equal("task-a", items[0].Id);
        Assert.Equal("Write the note", items[0].Title);

        var top = TodayTop3Parser.Top3(items);
        Assert.Equal(3, top.Count);
        Assert.Equal("task-b", top[0].Id);
        Assert.Equal("Call the bank", top[0].Title);
        Assert.Equal("task-a", top[1].Id);
        Assert.Equal("task-c", top[2].Id);
    }

    [Fact]
    public void Parse_reads_items_wrapper_and_keeps_id()
    {
        using var doc = JsonDocument.Parse("""
            { "items": [ { "id": "wrap-1", "title": "Wrapped", "focusRank": 1, "completed": false } ] }
            """);

        var items = TodayTop3Parser.Parse(doc.RootElement);
        Assert.Single(items);
        Assert.Equal("wrap-1", items[0].Id);
        Assert.Equal("Wrapped", items[0].Title);
        Assert.False(items[0].Done);
    }

    [Fact]
    public void Open_task_posts_complete_with_url_id_matching_body()
    {
        var item = new TodayTop3Parser.Item("abc123", "Write the note", 1, false);

        Assert.True(TaskCheckOffPolicy.CanComplete(item));
        Assert.Equal("Tasks/abc123/complete", TaskCheckOffPolicy.CompletePath(item.Id));

        var body = TaskCheckOffPolicy.BuildBody(item.Id);
        Assert.Equal("abc123", body["id"]);
        Assert.Single(body);
        Assert.Equal("/api/Tasks/today", TaskCheckOffPolicy.TodaySource);
    }

    [Fact]
    public void Already_completed_is_skipped_and_never_uncompletes()
    {
        var done = new TodayTop3Parser.Item("done-1", "Finished", 1, true);
        Assert.False(TaskCheckOffPolicy.CanComplete(done));
        Assert.True(TaskCheckOffPolicy.HasId(done));
    }

    [Fact]
    public void Missing_id_cannot_complete_and_does_not_post()
    {
        var noId = new TodayTop3Parser.Item("", "Untitled row", 1, false);
        var blank = new TodayTop3Parser.Item("  ", "Blank id", 2, false);
        Assert.False(TaskCheckOffPolicy.CanComplete(noId));
        Assert.False(TaskCheckOffPolicy.CanComplete(blank));
        Assert.False(TaskCheckOffPolicy.HasId(noId));
        Assert.Equal("Task id missing", TaskCheckOffPolicy.MissingIdNote);
    }

    [Fact]
    public void Failure_note_is_short_and_check_off_is_never_topmost_or_fullscreen()
    {
        Assert.Equal("Could not complete task", TaskCheckOffPolicy.FailureCopy(400));
        Assert.Equal("Could not complete task", TaskCheckOffPolicy.FailureCopy(500));
        Assert.Equal("Can't reach Anchor", TaskCheckOffPolicy.FailureCopy(0));
        Assert.True(TaskCheckOffPolicy.FailureNote.Length <= 32);
        Assert.False(TaskCheckOffPolicy.AllowTopmost);
        Assert.False(TaskCheckOffPolicy.AllowFullscreen);
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_task_check_off_is_added()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
        Assert.True(PcSafety.IsEmergencyExitHotkey(PcSafety.EmergencyExitModifiers, PcSafety.VkQ));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: true, shiftHeld: false));
        Assert.False(QuickAddTaskPolicy.AllowTopmost);
        Assert.False(QuickAddTaskPolicy.AllowFullscreen);
        Assert.False(HabitCheckOffPolicy.AllowTopmost);
        Assert.False(HabitCheckOffPolicy.AllowFullscreen);
    }
}

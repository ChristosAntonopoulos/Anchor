using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class ScheduleChecklistCheckOffPolicyTests
{
    [Fact]
    public void ParseSchedule_reads_checklist_items_and_orders_them()
    {
        using var doc = JsonDocument.Parse("""
            [
              {
                "id": "b1",
                "title": "Deep work",
                "startTime": "10:00",
                "endTime": "12:00",
                "skipped": false,
                "checklistItems": [
                  { "id": "c2", "title": "Ship note", "durationMinutes": 20, "completed": true, "order": 2 },
                  { "id": "c1", "title": "Write tests", "durationMinutes": 25, "completed": false, "order": 1 }
                ]
              }
            ]
            """);

        var blocks = TodayScheduleParser.ParseSchedule(doc.RootElement);
        Assert.Single(blocks);
        Assert.Equal("b1", blocks[0].Id);
        Assert.Equal("Deep work", blocks[0].Title);
        Assert.Equal("10:00", blocks[0].StartTime);
        Assert.Equal("12:00", blocks[0].EndTime);
        Assert.False(blocks[0].Skipped);

        var items = blocks[0].ChecklistItems;
        Assert.Equal(2, items.Count);
        Assert.Equal("c1", items[0].Id);
        Assert.Equal("Write tests", items[0].Title);
        Assert.Equal(25, items[0].DurationMinutes);
        Assert.False(items[0].Completed);
        Assert.Equal(1, items[0].Order);
        Assert.Equal("c2", items[1].Id);
        Assert.Equal("Ship note", items[1].Title);
        Assert.Equal(20, items[1].DurationMinutes);
        Assert.True(items[1].Completed);
        Assert.Equal(2, items[1].Order);
    }

    [Fact]
    public void ParseSchedule_empty_or_missing_checklist_stays_empty()
    {
        using var doc = JsonDocument.Parse("""
            [
              { "id": "b1", "title": "Standup", "startTime": "09:00", "endTime": "09:15" },
              { "id": "b2", "title": "Focus", "startTime": "09:15", "endTime": "11:00", "checklistItems": [] }
            ]
            """);

        var blocks = TodayScheduleParser.ParseSchedule(doc.RootElement);
        Assert.Equal(2, blocks.Count);
        Assert.Empty(blocks[0].ChecklistItems);
        Assert.Empty(blocks[1].ChecklistItems);
        Assert.Equal("Standup", blocks[0].Title);
        Assert.Equal("b1", blocks[0].Id);
    }

    [Fact]
    public void Open_item_patches_completed_true_with_ids_from_get()
    {
        var item = new TodayScheduleParser.ChecklistItem("c1", "Write tests", 25, false, 1);
        Assert.True(ScheduleChecklistCheckOffPolicy.CanToggle("b1", item));
        Assert.True(ScheduleChecklistCheckOffPolicy.NextCompleted(item));
        Assert.Equal("schedule/b1/checklist/c1", ScheduleChecklistCheckOffPolicy.PatchPath("b1", item.Id));

        var body = ScheduleChecklistCheckOffPolicy.BuildBody(true);
        Assert.Equal(true, body["completed"]);
        Assert.Single(body);
        Assert.Equal("/api/schedule", ScheduleChecklistCheckOffPolicy.ScheduleSource);
    }

    [Fact]
    public void Done_item_patches_completed_false()
    {
        var item = new TodayScheduleParser.ChecklistItem("c2", "Ship note", 20, true, 2);
        Assert.True(ScheduleChecklistCheckOffPolicy.CanToggle("b1", item));
        Assert.False(ScheduleChecklistCheckOffPolicy.NextCompleted(item));
        Assert.Equal(false, ScheduleChecklistCheckOffPolicy.BuildBody(false)["completed"]);
        Assert.Equal("schedule/b1/checklist/c2", ScheduleChecklistCheckOffPolicy.PatchPath("b1", "c2"));
    }

    [Fact]
    public void Missing_block_or_item_id_cannot_patch()
    {
        var item = new TodayScheduleParser.ChecklistItem("c1", "Write tests", 25, false, 1);
        var noItem = new TodayScheduleParser.ChecklistItem("", "Untitled row", 10, false, 1);
        var blankItem = new TodayScheduleParser.ChecklistItem("  ", "Blank id", 10, false, 1);
        Assert.False(ScheduleChecklistCheckOffPolicy.CanToggle("", item));
        Assert.False(ScheduleChecklistCheckOffPolicy.CanToggle("  ", item));
        Assert.False(ScheduleChecklistCheckOffPolicy.CanToggle("b1", noItem));
        Assert.False(ScheduleChecklistCheckOffPolicy.CanToggle("b1", blankItem));
        Assert.Equal("Checklist id missing", ScheduleChecklistCheckOffPolicy.MissingIdNote);
    }

    [Fact]
    public void Failure_note_is_short_and_toggle_is_never_topmost_or_fullscreen()
    {
        Assert.Equal("Could not update checklist", ScheduleChecklistCheckOffPolicy.FailureCopy(true));
        Assert.Equal("Can't reach Anchor", ScheduleChecklistCheckOffPolicy.FailureCopy(false));
        Assert.True(ScheduleChecklistCheckOffPolicy.FailureNote.Length <= 32);
        Assert.False(ScheduleChecklistCheckOffPolicy.AllowTopmost);
        Assert.False(ScheduleChecklistCheckOffPolicy.AllowFullscreen);
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_schedule_checklist_is_added()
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
        Assert.False(TaskCheckOffPolicy.AllowTopmost);
    }
}

using POS.Core.Entities.Schedule;
using POS.Core.Schedule;
using Xunit;

namespace POS.Application.Tests;

public class ScheduleChecklistRebuildTests
{
    [Fact]
    public void Empty_or_missing_checklist_needs_rebuild()
    {
        Assert.True(ScheduleChecklistBuilder.NeedsRebuild(ScheduleChecklistBuilder.CurrentChecklistVersion, null));
        Assert.True(ScheduleChecklistBuilder.NeedsRebuild(ScheduleChecklistBuilder.CurrentChecklistVersion, []));
    }

    [Fact]
    public void Older_checklist_version_needs_rebuild()
    {
        var items = EqualDurationItems();
        Assert.True(ScheduleChecklistBuilder.NeedsRebuild(ScheduleChecklistBuilder.CurrentChecklistVersion - 1, items));
    }

    [Fact]
    public void Current_version_keeps_ids_when_every_step_has_the_same_duration()
    {
        var items = EqualDurationItems();
        Assert.True(ScheduleChecklistBuilder.LooksLikeLegacyEqualSplit(items));
        Assert.False(ScheduleChecklistBuilder.NeedsRebuild(ScheduleChecklistBuilder.CurrentChecklistVersion, items));
        Assert.Equal("keep-a", items[0].Id);
        Assert.Equal("keep-b", items[1].Id);
    }

    [Fact]
    public void Rebuild_mints_new_ids_so_toggle_by_previous_id_would_miss()
    {
        var block = new ScheduleBlockInstance
        {
            Title = "Custom routine",
            StartTime = "10:00",
            EndTime = "11:00",
            RoutineActivities = ["Prep", "Focus"]
        };
        var existing = EqualDurationItems();
        var rebuilt = ScheduleChecklistBuilder.RebuildPreservingCompletion(block, existing);

        Assert.Equal(2, rebuilt.Count);
        Assert.DoesNotContain(rebuilt, item => item.Id is "keep-a" or "keep-b");
        Assert.False(ScheduleChecklistBuilder.NeedsRebuild(ScheduleChecklistBuilder.CurrentChecklistVersion, existing));
    }

    private static List<ScheduleChecklistItem> EqualDurationItems() =>
    [
        new() { Id = "keep-a", Title = "Prep", DurationMinutes = 5, Completed = false, Order = 0 },
        new() { Id = "keep-b", Title = "Focus", DurationMinutes = 5, Completed = true, Order = 1 }
    ];
}

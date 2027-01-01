using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class HabitCheckOffPolicyTests
{
    [Fact]
    public void Open_toggle_posts_checked_true_with_ids_from_get()
    {
        var item = new TodayHabitsParser.Item(
            "Morning", "Stretch", TodayHabitsParser.Kind.Toggle, false, 0, "75Hard", "Workout1");

        Assert.True(HabitCheckOffPolicy.CanCheck(item));
        Assert.True(HabitCheckOffPolicy.NextChecked(item));

        var body = HabitCheckOffPolicy.BuildBody(item);
        Assert.Equal("Workout1", body["itemId"]);
        Assert.Equal("75Hard", body["blockId"]);
        Assert.Equal(true, body["checked"]);
        Assert.Equal(3, body.Count);
    }

    [Fact]
    public void Done_toggle_posts_checked_false_with_same_ids()
    {
        var item = new TodayHabitsParser.Item(
            "Evening", "Walk the dog", TodayHabitsParser.Kind.Toggle, true, 0, "HabitTracking", "x1");

        Assert.False(HabitCheckOffPolicy.NextChecked(item));
        var body = HabitCheckOffPolicy.BuildBody(item);
        Assert.Equal("x1", body["itemId"]);
        Assert.Equal("HabitTracking", body["blockId"]);
        Assert.Equal(false, body["checked"]);
    }

    [Fact]
    public void Counter_increments_on_the_same_check_endpoint_without_checked()
    {
        var item = new TodayHabitsParser.Item(
            "Morning", "Glasses of water", TodayHabitsParser.Kind.Counter, false, 4, "75Hard", "Hydration");

        Assert.Null(HabitCheckOffPolicy.NextChecked(item));
        var body = HabitCheckOffPolicy.BuildBody(item);
        Assert.Equal("Hydration", body["itemId"]);
        Assert.Equal("75Hard", body["blockId"]);
        Assert.False(body.ContainsKey("checked"));
        Assert.Equal("assistant/discipline/check", HabitCheckOffPolicy.CheckPath);
        Assert.Equal("/api/discipline", HabitCheckOffPolicy.DisciplineSource);
    }

    [Fact]
    public void Missing_itemId_or_blockId_cannot_check_off()
    {
        var noItem = new TodayHabitsParser.Item(
            "Morning", "Stretch", TodayHabitsParser.Kind.Toggle, false, 0, "75Hard", "");
        var noBlock = new TodayHabitsParser.Item(
            "Morning", "Stretch", TodayHabitsParser.Kind.Toggle, false, 0, " ", "Workout1");
        Assert.False(HabitCheckOffPolicy.CanCheck(noItem));
        Assert.False(HabitCheckOffPolicy.CanCheck(noBlock));
        Assert.Equal("Habit id missing", HabitCheckOffPolicy.MissingIdNote);
    }

    [Fact]
    public void Failure_note_is_short_and_check_off_is_never_topmost_or_fullscreen()
    {
        Assert.Equal("Could not update habit", HabitCheckOffPolicy.FailureCopy(400));
        Assert.Equal("Could not update habit", HabitCheckOffPolicy.FailureCopy(500));
        Assert.Equal("Can't reach Anchor", HabitCheckOffPolicy.FailureCopy(0));
        Assert.True(HabitCheckOffPolicy.FailureNote.Length <= 32);
        Assert.False(HabitCheckOffPolicy.AllowTopmost);
        Assert.False(HabitCheckOffPolicy.AllowFullscreen);
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_habit_check_off_is_added()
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
    }
}

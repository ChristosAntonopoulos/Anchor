using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class RoutineReminderPolicyTests
{
    [Fact]
    public void Schedule_prefers_routine_blocks_that_are_not_skipped()
    {
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "w1", "title": "Deep work", "startTime": "10:00", "isRoutine": false, "skipped": false },
              { "id": "m1", "title": "Morning Routine", "startTime": "07:15", "isRoutine": true, "skipped": false },
              { "id": "n1", "title": "Evening Routine", "startTime": "21:30", "isRoutine": true, "skipped": true }
            ]
            """);

        var reminders = RoutineReminderPolicy.Resolve(
            schedule.RootElement, scheduleOk: true,
            routines: null, routinesOk: false);

        Assert.Single(reminders);
        Assert.Equal("schedule:m1", reminders[0].Key);
        Assert.Equal("Morning Routine", reminders[0].Title);
        Assert.Equal("07:15", reminders[0].StartTime);
        Assert.Equal(new TimeSpan(7, 15, 0), reminders[0].Start);
    }

    [Fact]
    public void Schedule_routine_without_startTime_is_dropped_and_does_not_invent_a_time()
    {
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "m1", "title": "Morning Routine", "isRoutine": true, "skipped": false }
            ]
            """);
        using var routines = JsonDocument.Parse("""
            [
              { "key": "morning", "title": "Morning Routine", "startTime": "07:15", "triggerHour": 7, "triggerMinute": 15 }
            ]
            """);

        var reminders = RoutineReminderPolicy.Resolve(
            schedule.RootElement, scheduleOk: true,
            routines.RootElement, routinesOk: true);

        Assert.Empty(reminders);
        Assert.Equal(1, RoutineReminderPolicy.CountScheduleRoutineBlocks(schedule.RootElement));
    }

    [Fact]
    public void Falls_back_to_assistant_routines_when_schedule_has_no_routine_blocks()
    {
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "w1", "title": "Deep work", "startTime": "10:00", "isRoutine": false }
            ]
            """);
        using var routines = JsonDocument.Parse("""
            [
              { "key": "morning", "title": "Morning Routine", "startTime": "07:15" },
              { "key": "night", "title": "Evening Routine", "triggerHour": 21, "triggerMinute": 30 },
              { "key": "other", "title": "Skip me", "startTime": "12:00" }
            ]
            """);

        var reminders = RoutineReminderPolicy.Resolve(
            schedule.RootElement, scheduleOk: true,
            routines.RootElement, routinesOk: true);

        Assert.Equal(2, reminders.Count);
        Assert.Equal("routine:morning", reminders[0].Key);
        Assert.Equal("07:15", reminders[0].StartTime);
        Assert.Equal("routine:night", reminders[1].Key);
        Assert.Equal("21:30", reminders[1].StartTime);
        Assert.Equal("Evening Routine", reminders[1].Title);
    }

    [Fact]
    public void Fallback_does_not_invent_a_time_when_start_and_triggers_are_missing()
    {
        using var schedule = JsonDocument.Parse("[]");
        using var routines = JsonDocument.Parse("""
            [
              { "key": "morning", "title": "Morning Routine" },
              { "key": "night", "title": "Evening Routine", "triggerHour": 21 }
            ]
            """);

        var reminders = RoutineReminderPolicy.Resolve(
            schedule.RootElement, scheduleOk: true,
            routines.RootElement, routinesOk: true);

        Assert.Empty(reminders);
    }

    [Fact]
    public void Unreachable_schedule_skips_and_does_not_guess_from_routines()
    {
        using var routines = JsonDocument.Parse("""
            [ { "key": "morning", "title": "Morning Routine", "startTime": "07:15" } ]
            """);

        var reminders = RoutineReminderPolicy.Resolve(
            schedule: null, scheduleOk: false,
            routines.RootElement, routinesOk: true);

        Assert.Empty(reminders);
    }

    [Fact]
    public void Unreachable_routines_skip_fallback_when_schedule_has_no_routine_blocks()
    {
        using var schedule = JsonDocument.Parse("[]");
        var reminders = RoutineReminderPolicy.Resolve(
            schedule.RootElement, scheduleOk: true,
            routines: null, routinesOk: false);
        Assert.Empty(reminders);
    }

    [Fact]
    public void Due_when_local_time_reaches_start_and_not_yet_shown()
    {
        var reminder = new RoutineReminderPolicy.Reminder(
            "schedule:m1", "Morning Routine", "07:15", new TimeSpan(7, 15, 0));
        var now = new DateTime(2027, 1, 1, 7, 15, 0);

        var due = RoutineReminderPolicy.Due(
            new[] { reminder }, now, shownToday: new HashSet<string>(),
            safeCli: false, shiftHeldAtStart: false, dataAvailable: true);

        Assert.Single(due);
        Assert.Equal("schedule:m1", due[0].Key);
    }

    [Fact]
    public void Not_due_before_start()
    {
        var reminder = new RoutineReminderPolicy.Reminder(
            "schedule:m1", "Morning Routine", "07:15", new TimeSpan(7, 15, 0));
        var now = new DateTime(2027, 1, 1, 7, 14, 59);

        var due = RoutineReminderPolicy.Due(
            new[] { reminder }, now, shownToday: new HashSet<string>(),
            safeCli: false, shiftHeldAtStart: false, dataAvailable: true);

        Assert.Empty(due);
    }

    [Fact]
    public void Dedupe_skips_a_routine_already_shown_today()
    {
        var reminder = new RoutineReminderPolicy.Reminder(
            "routine:morning", "Morning Routine", "07:15", new TimeSpan(7, 15, 0));
        var now = new DateTime(2027, 1, 1, 9, 0, 0);
        var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "routine:morning" };

        var due = RoutineReminderPolicy.Due(
            new[] { reminder }, now, shown,
            safeCli: false, shiftHeldAtStart: false, dataAvailable: true);

        Assert.Empty(due);
    }

    [Fact]
    public void Persist_roundtrip_keeps_shown_keys_for_the_same_local_day_only()
    {
        var day = new DateTime(2027, 1, 1, 8, 0, 0);
        var json = RoutineReminderPolicy.SerializeShownKeys(day, new[] { "schedule:m1", "routine:night" });

        var sameDay = RoutineReminderPolicy.LoadShownKeys(json, day.AddHours(3));
        Assert.Contains("schedule:m1", sameDay);
        Assert.Contains("routine:night", sameDay);

        var nextDay = RoutineReminderPolicy.LoadShownKeys(json, day.AddDays(1));
        Assert.Empty(nextDay);
    }

    [Fact]
    public void Safe_mode_shift_or_cli_does_not_schedule_or_show()
    {
        Assert.True(RoutineReminderPolicy.IsSafeMode(safeCli: true, shiftHeldAtStart: false));
        Assert.True(RoutineReminderPolicy.IsSafeMode(safeCli: false, shiftHeldAtStart: true));
        Assert.False(RoutineReminderPolicy.MaySchedule(safeCli: true, shiftHeldAtStart: false));
        Assert.False(RoutineReminderPolicy.MaySchedule(safeCli: false, shiftHeldAtStart: true));
        Assert.True(RoutineReminderPolicy.MaySchedule(safeCli: false, shiftHeldAtStart: false));

        var reminder = new RoutineReminderPolicy.Reminder(
            "schedule:m1", "Morning Routine", "07:15", new TimeSpan(7, 15, 0));
        var now = new DateTime(2027, 1, 1, 8, 0, 0);

        Assert.Empty(RoutineReminderPolicy.Due(
            new[] { reminder }, now, shownToday: new HashSet<string>(),
            safeCli: true, shiftHeldAtStart: false, dataAvailable: true));
        Assert.Empty(RoutineReminderPolicy.Due(
            new[] { reminder }, now, shownToday: new HashSet<string>(),
            safeCli: false, shiftHeldAtStart: true, dataAvailable: true));
    }

    [Fact]
    public void No_home_is_not_safe_mode_for_reminders()
    {
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: true, safeCli: false, shiftHeld: false));
        Assert.True(RoutineReminderPolicy.MaySchedule(safeCli: false, shiftHeldAtStart: false));
    }

    [Fact]
    public void Unreachable_data_skips_due_reminders()
    {
        var reminder = new RoutineReminderPolicy.Reminder(
            "schedule:m1", "Morning Routine", "07:15", new TimeSpan(7, 15, 0));
        var due = RoutineReminderPolicy.Due(
            new[] { reminder }, new DateTime(2027, 1, 1, 8, 0, 0),
            shownToday: new HashSet<string>(),
            safeCli: false, shiftHeldAtStart: false, dataAvailable: false);
        Assert.Empty(due);
    }

    [Fact]
    public void Balloon_policy_stays_tray_only_with_no_cover_or_focus_steal()
    {
        Assert.False(RoutineReminderPolicy.AllowTopmost);
        Assert.False(RoutineReminderPolicy.AllowFocusSteal);
        Assert.False(RoutineReminderPolicy.OpenCoverOnClick);
        Assert.False(RoutineReminderPolicy.AllowBlockingDialog);
        Assert.Equal("schedule", RoutineReminderPolicy.SchedulePath);
        Assert.Equal("assistant/routines", RoutineReminderPolicy.RoutinesPath);
    }
}

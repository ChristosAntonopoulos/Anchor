using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class CurrentModeTests
{
    [Fact]
    public void ParseCurrent_reads_title_times_and_entryAction_from_today()
    {
        using var today = JsonDocument.Parse("""
            {
              "currentBlock": {
                "id": "bbb",
                "title": "Deep work",
                "startTime": "10:00",
                "endTime": "12:00",
                "entryAction": "Open the spec"
              }
            }
            """);

        var current = CurrentModeParser.ParseCurrent(today.RootElement);

        Assert.NotNull(current);
        Assert.Equal("Deep work", current.Value.Title);
        Assert.Equal("10:00", current.Value.StartTime);
        Assert.Equal("12:00", current.Value.EndTime);
        Assert.Equal("Open the spec", current.Value.EntryAction);
        Assert.Equal("10:00–12:00", CurrentModeParser.FormatRange(current.Value.StartTime, current.Value.EndTime));
    }

    [Fact]
    public void ParseCurrent_omits_entryAction_when_absent()
    {
        using var today = JsonDocument.Parse("""
            { "currentBlock": { "id": "aaa", "title": "Standup", "startTime": "09:00", "endTime": "09:15" } }
            """);

        var current = CurrentModeParser.ParseCurrent(today.RootElement);
        Assert.NotNull(current);
        Assert.Equal("Standup", current.Value.Title);
        Assert.Equal(string.Empty, current.Value.EntryAction);
    }

    [Fact]
    public void ParseCurrent_does_not_invent_a_block_when_payload_is_empty()
    {
        Assert.Null(CurrentModeParser.ParseCurrent(null));
        using var missing = JsonDocument.Parse("""{ "date": "2027-01-01" }""");
        Assert.Null(CurrentModeParser.ParseCurrent(missing.RootElement));
        using var empty = JsonDocument.Parse("""
            { "currentBlock": { "id": "", "title": "", "startTime": "", "endTime": "" } }
            """);
        Assert.Null(CurrentModeParser.ParseCurrent(empty.RootElement));
        using var untitled = JsonDocument.Parse("""
            { "currentBlock": { "id": "x", "title": "", "startTime": "08:00", "endTime": "09:00" } }
            """);
        var current = CurrentModeParser.ParseCurrent(untitled.RootElement);
        Assert.NotNull(current);
        Assert.Equal(string.Empty, current.Value.Title);
    }

    [Fact]
    public void ParseNext_returns_the_following_schedule_block_after_current()
    {
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "aaa", "title": "Standup", "startTime": "09:00", "endTime": "09:15" },
              { "id": "bbb", "title": "Focus", "startTime": "09:15", "endTime": "11:00" },
              { "id": "ccc", "title": "Review", "startTime": "11:00", "endTime": "11:30" }
            ]
            """);
        using var today = JsonDocument.Parse("""
            { "currentBlock": { "id": "bbb", "title": "Focus", "startTime": "09:15", "endTime": "11:00" } }
            """);

        var current = CurrentModeParser.ParseCurrent(today.RootElement);
        var next = CurrentModeParser.ParseNext(schedule.RootElement, current);

        Assert.NotNull(next);
        Assert.Equal("Review", next.Value.Title);
        Assert.Equal("11:00", next.Value.StartTime);
        Assert.Equal("ccc", next.Value.Id);
    }

    [Fact]
    public void ParseNext_uses_schedule_when_there_is_no_current_block()
    {
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "aaa", "title": "Morning", "startTime": "07:00", "endTime": "08:00" },
              { "id": "bbb", "title": "Deep work", "startTime": "10:00", "endTime": "12:00", "skipped": true },
              { "id": "ccc", "title": "Walk", "startTime": "12:00", "endTime": "12:30" }
            ]
            """);

        var next = CurrentModeParser.ParseNext(schedule.RootElement, current: null, now: TimeSpan.FromHours(9));

        Assert.NotNull(next);
        Assert.Equal("Walk", next.Value.Title);
        Assert.Equal("12:00", next.Value.StartTime);
    }

    [Fact]
    public void ParseNext_does_not_invent_blocks_when_schedule_is_missing()
    {
        Assert.Null(CurrentModeParser.ParseNext(null, current: null));
        using var empty = JsonDocument.Parse("[]");
        Assert.Null(CurrentModeParser.ParseNext(empty.RootElement, current: null));
    }

    [Fact]
    public void EnsureCurrentMode_adds_widget_without_wiping_existing_widgets()
    {
        using var saved = JsonDocument.Parse("""
            {
              "schemaVersion": 1,
              "revision": 4,
              "grid": { "columns": 12, "rowHeight": 120, "gap": 12 },
              "widgets": [
                { "instanceId": "clock-1", "type": "clock", "x": 0, "y": 0, "w": 4, "h": 2, "visible": true },
                { "instanceId": "today-1", "type": "today_top3", "x": 4, "y": 0, "w": 6, "h": 3, "visible": true },
                { "instanceId": "schedule-1", "type": "today_schedule", "x": 0, "y": 3, "w": 10, "h": 4, "visible": true },
                { "instanceId": "habits-1", "type": "today_habits", "x": 0, "y": 7, "w": 10, "h": 4, "visible": true }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureCurrentMode(saved.RootElement);
        Assert.True(ensured.TryGetProperty("widgets", out var widgets));
        Assert.Equal(5, widgets.GetArrayLength());
        Assert.Equal("clock", widgets[0].GetProperty("type").GetString());
        Assert.Equal("today_top3", widgets[1].GetProperty("type").GetString());
        Assert.Equal("today_schedule", widgets[2].GetProperty("type").GetString());
        Assert.Equal("today_habits", widgets[3].GetProperty("type").GetString());
        Assert.Equal("current_mode", widgets[4].GetProperty("type").GetString());
        Assert.Equal(11, widgets[4].GetProperty("y").GetInt32());
        Assert.Equal("mode-1", widgets[4].GetProperty("instanceId").GetString());
        Assert.Equal(4, ensured.GetProperty("revision").GetInt32());
    }

    [Fact]
    public void EnsureMissingHomeWidgets_keeps_saved_widgets_and_gains_current_mode()
    {
        using var saved = JsonDocument.Parse("""
            {
              "revision": 9,
              "widgets": [
                { "instanceId": "clock-1", "type": "clock", "x": 0, "y": 0, "w": 4, "h": 2, "visible": true },
                { "instanceId": "schedule-1", "type": "today_schedule", "x": 0, "y": 2, "w": 10, "h": 4, "visible": true },
                { "instanceId": "habits-1", "type": "today_habits", "x": 0, "y": 6, "w": 10, "h": 4, "visible": true }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureMissingHomeWidgets(saved.RootElement);
        var widgets = ensured.GetProperty("widgets");
        Assert.Equal(5, widgets.GetArrayLength());
        Assert.Equal("clock-1", widgets[0].GetProperty("instanceId").GetString());
        Assert.Equal("schedule-1", widgets[1].GetProperty("instanceId").GetString());
        Assert.Equal("habits-1", widgets[2].GetProperty("instanceId").GetString());
        Assert.Equal("current_mode", widgets[3].GetProperty("type").GetString());
        Assert.Equal(10, widgets[3].GetProperty("y").GetInt32());
        Assert.Equal("today_steps", widgets[4].GetProperty("type").GetString());
        Assert.Equal(14, widgets[4].GetProperty("y").GetInt32());
        Assert.Equal(9, ensured.GetProperty("revision").GetInt32());
    }

    [Fact]
    public void EnsureCurrentMode_is_noop_when_widget_already_present()
    {
        using var saved = JsonDocument.Parse("""
            {
              "widgets": [
                { "instanceId": "mode-custom", "type": "current_mode", "x": 2, "y": 1, "w": 8, "h": 3, "visible": false }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureCurrentMode(saved.RootElement);
        var widgets = ensured.GetProperty("widgets");
        Assert.Equal(1, widgets.GetArrayLength());
        Assert.Equal("mode-custom", widgets[0].GetProperty("instanceId").GetString());
        Assert.False(widgets[0].GetProperty("visible").GetBoolean());
    }
}

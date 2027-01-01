using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class TodayScheduleTests
{
    [Fact]
    public void ParseSchedule_reads_title_and_times_from_api_array()
    {
        using var doc = JsonDocument.Parse("""
            [
              { "id": "b2", "title": "Deep work", "startTime": "10:00", "endTime": "12:00" },
              { "id": "b1", "title": "Morning routine", "startTime": "07:30", "endTime": "08:15", "skipped": false }
            ]
            """);

        var blocks = TodayScheduleParser.ParseSchedule(doc.RootElement);

        Assert.Equal(2, blocks.Count);
        Assert.Equal("Morning routine", blocks[0].Title);
        Assert.Equal("07:30", blocks[0].StartTime);
        Assert.Equal("08:15", blocks[0].EndTime);
        Assert.Equal("Deep work", blocks[1].Title);
        Assert.Equal("10:00–12:00", TodayScheduleParser.FormatRange(blocks[1].StartTime, blocks[1].EndTime));
        Assert.Equal("b1", blocks[0].Id);
        Assert.Equal("b2", blocks[1].Id);
        Assert.False(blocks[0].Skipped);
        Assert.Empty(blocks[0].ChecklistItems);
        Assert.Empty(blocks[1].ChecklistItems);
    }

    [Fact]
    public void ParseSchedule_does_not_invent_blocks_when_payload_missing()
    {
        Assert.Empty(TodayScheduleParser.ParseSchedule(null));
        using var empty = JsonDocument.Parse("[]");
        Assert.Empty(TodayScheduleParser.ParseSchedule(empty.RootElement));
    }

    [Fact]
    public void CurrentBlock_from_today_highlights_matching_schedule_row()
    {
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "aaa", "title": "Standup", "startTime": "09:00", "endTime": "09:15" },
              { "id": "bbb", "title": "Focus", "startTime": "09:15", "endTime": "11:00" }
            ]
            """);
        using var today = JsonDocument.Parse("""
            { "currentBlock": { "id": "bbb", "title": "Focus", "startTime": "09:15", "endTime": "11:00" } }
            """);

        var blocks = TodayScheduleParser.ParseSchedule(schedule.RootElement);
        var current = TodayScheduleParser.ParseCurrentBlock(today.RootElement);

        Assert.NotNull(current);
        Assert.False(TodayScheduleParser.IsCurrent(blocks[0], current));
        Assert.True(TodayScheduleParser.IsCurrent(blocks[1], current));
    }

    [Fact]
    public void Empty_currentBlock_from_today_is_ignored()
    {
        using var today = JsonDocument.Parse("""
            { "currentBlock": { "id": "", "title": "", "startTime": "", "endTime": "" } }
            """);
        Assert.Null(TodayScheduleParser.ParseCurrentBlock(today.RootElement));
    }

    [Fact]
    public void EnsureTodaySchedule_adds_widget_without_wiping_existing_widgets()
    {
        using var saved = JsonDocument.Parse("""
            {
              "schemaVersion": 1,
              "revision": 4,
              "grid": { "columns": 12, "rowHeight": 120, "gap": 12 },
              "widgets": [
                { "instanceId": "clock-1", "type": "clock", "x": 0, "y": 0, "w": 4, "h": 2, "visible": true },
                { "instanceId": "today-1", "type": "today_top3", "x": 4, "y": 0, "w": 6, "h": 3, "visible": true }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureTodaySchedule(saved.RootElement);
        Assert.True(ensured.TryGetProperty("widgets", out var widgets));
        Assert.Equal(3, widgets.GetArrayLength());
        Assert.Equal("clock", widgets[0].GetProperty("type").GetString());
        Assert.Equal("today_top3", widgets[1].GetProperty("type").GetString());
        Assert.Equal("today_schedule", widgets[2].GetProperty("type").GetString());
        Assert.Equal(3, widgets[2].GetProperty("y").GetInt32());
        Assert.Equal("schedule-1", widgets[2].GetProperty("instanceId").GetString());
        Assert.Equal(4, ensured.GetProperty("revision").GetInt32());
    }

    [Fact]
    public void EnsureTodaySchedule_is_noop_when_widget_already_present()
    {
        using var saved = JsonDocument.Parse("""
            {
              "widgets": [
                { "instanceId": "schedule-custom", "type": "today_schedule", "x": 2, "y": 1, "w": 8, "h": 3, "visible": false }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureTodaySchedule(saved.RootElement);
        var widgets = ensured.GetProperty("widgets");
        Assert.Equal(1, widgets.GetArrayLength());
        Assert.Equal("schedule-custom", widgets[0].GetProperty("instanceId").GetString());
        Assert.False(widgets[0].GetProperty("visible").GetBoolean());
    }
}

using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class TodayStepsTests
{
    [Fact]
    public void Parse_reads_steps_and_dailyGoal_from_today_payload()
    {
        using var doc = JsonDocument.Parse("""
            { "date": "2027-01-01", "steps": 4321, "dailyGoal": 7500, "source": "health_connect" }
            """);

        var snapshot = TodayStepsParser.Parse(doc.RootElement);

        Assert.NotNull(snapshot);
        Assert.Equal(4321, snapshot.Value.Steps);
        Assert.Equal(7500, snapshot.Value.DailyGoal);
        Assert.Equal("4321 / 7500", TodayStepsParser.Format(snapshot.Value));
    }

    [Fact]
    public void Parse_shows_steps_alone_when_dailyGoal_is_missing()
    {
        using var doc = JsonDocument.Parse("""{ "steps": 1200 }""");

        var snapshot = TodayStepsParser.Parse(doc.RootElement);

        Assert.NotNull(snapshot);
        Assert.Equal(1200, snapshot.Value.Steps);
        Assert.Null(snapshot.Value.DailyGoal);
        Assert.Equal("1200", TodayStepsParser.Format(snapshot.Value));
    }

    [Fact]
    public void Parse_does_not_invent_a_count_when_payload_or_steps_are_missing()
    {
        Assert.Null(TodayStepsParser.Parse(null));
        using var empty = JsonDocument.Parse("""{ "date": "2027-01-01", "dailyGoal": 8000 }""");
        Assert.Null(TodayStepsParser.Parse(empty.RootElement));
        using var named = JsonDocument.Parse("""{ "steps": "many", "dailyGoal": 8000 }""");
        Assert.Null(TodayStepsParser.Parse(named.RootElement));
    }

    [Fact]
    public void Parse_reads_zero_steps_from_the_payload()
    {
        using var doc = JsonDocument.Parse("""{ "steps": 0, "dailyGoal": 8000 }""");

        var snapshot = TodayStepsParser.Parse(doc.RootElement);

        Assert.NotNull(snapshot);
        Assert.Equal(0, snapshot.Value.Steps);
        Assert.Equal("0 / 8000", TodayStepsParser.Format(snapshot.Value));
    }

    [Fact]
    public void Parse_unwraps_envelope_data()
    {
        using var doc = JsonDocument.Parse("""
            { "success": true, "data": { "steps": 99, "dailyGoal": 5000 } }
            """);

        var snapshot = TodayStepsParser.Parse(doc.RootElement);

        Assert.NotNull(snapshot);
        Assert.Equal(99, snapshot.Value.Steps);
        Assert.Equal(5000, snapshot.Value.DailyGoal);
    }

    [Fact]
    public void Missing_or_unreachable_keeps_loading_and_unreachable_placeholders()
    {
        Assert.Equal(
            WidgetPlaceholder.Loading,
            WidgetPlaceholder.ForBody(
                receivedCallback: false,
                hasData: false,
                offline: false,
                isEmpty: true,
                emptyCopy: "No steps"));
        Assert.Equal(
            WidgetPlaceholder.Unreachable,
            WidgetPlaceholder.ForBody(
                receivedCallback: true,
                hasData: false,
                offline: true,
                isEmpty: true,
                emptyCopy: "No steps"));
    }

    [Fact]
    public void EnsureTodaySteps_adds_widget_without_wiping_existing_widgets()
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
                { "instanceId": "habits-1", "type": "today_habits", "x": 0, "y": 7, "w": 10, "h": 4, "visible": true },
                { "instanceId": "mode-1", "type": "current_mode", "x": 0, "y": 11, "w": 10, "h": 4, "visible": true }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureTodaySteps(saved.RootElement);
        Assert.True(ensured.TryGetProperty("widgets", out var widgets));
        Assert.Equal(6, widgets.GetArrayLength());
        Assert.Equal("clock", widgets[0].GetProperty("type").GetString());
        Assert.Equal("today_top3", widgets[1].GetProperty("type").GetString());
        Assert.Equal("today_schedule", widgets[2].GetProperty("type").GetString());
        Assert.Equal("today_habits", widgets[3].GetProperty("type").GetString());
        Assert.Equal("current_mode", widgets[4].GetProperty("type").GetString());
        Assert.Equal("today_steps", widgets[5].GetProperty("type").GetString());
        Assert.Equal(15, widgets[5].GetProperty("y").GetInt32());
        Assert.Equal("steps-1", widgets[5].GetProperty("instanceId").GetString());
        Assert.Equal(6, widgets[5].GetProperty("w").GetInt32());
        Assert.Equal(2, widgets[5].GetProperty("h").GetInt32());
        Assert.Equal(4, ensured.GetProperty("revision").GetInt32());
    }

    [Fact]
    public void EnsureMissingHomeWidgets_keeps_saved_widgets_and_gains_today_steps()
    {
        using var saved = JsonDocument.Parse("""
            {
              "revision": 9,
              "widgets": [
                { "instanceId": "clock-1", "type": "clock", "x": 0, "y": 0, "w": 4, "h": 2, "visible": true },
                { "instanceId": "schedule-1", "type": "today_schedule", "x": 0, "y": 2, "w": 10, "h": 4, "visible": true },
                { "instanceId": "habits-1", "type": "today_habits", "x": 0, "y": 6, "w": 10, "h": 4, "visible": true },
                { "instanceId": "mode-1", "type": "current_mode", "x": 0, "y": 10, "w": 10, "h": 4, "visible": true }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureMissingHomeWidgets(saved.RootElement);
        var widgets = ensured.GetProperty("widgets");
        Assert.Equal(5, widgets.GetArrayLength());
        Assert.Equal("clock-1", widgets[0].GetProperty("instanceId").GetString());
        Assert.Equal("schedule-1", widgets[1].GetProperty("instanceId").GetString());
        Assert.Equal("habits-1", widgets[2].GetProperty("instanceId").GetString());
        Assert.Equal("mode-1", widgets[3].GetProperty("instanceId").GetString());
        Assert.Equal("today_steps", widgets[4].GetProperty("type").GetString());
        Assert.Equal(14, widgets[4].GetProperty("y").GetInt32());
        Assert.Equal(9, ensured.GetProperty("revision").GetInt32());
    }

    [Fact]
    public void EnsureTodaySteps_is_noop_when_widget_already_present()
    {
        using var saved = JsonDocument.Parse("""
            {
              "widgets": [
                { "instanceId": "steps-custom", "type": "today_steps", "x": 2, "y": 1, "w": 4, "h": 2, "visible": false }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureTodaySteps(saved.RootElement);
        var widgets = ensured.GetProperty("widgets");
        Assert.Equal(1, widgets.GetArrayLength());
        Assert.Equal("steps-custom", widgets[0].GetProperty("instanceId").GetString());
        Assert.False(widgets[0].GetProperty("visible").GetBoolean());
    }
}

using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class TodayHabitsTests
{
    [Fact]
    public void Parse_reads_item_names_and_toggle_or_counter_from_discipline()
    {
        using var doc = JsonDocument.Parse("""
            {
              "blocks": [
                {
                  "blockId": "custom-a",
                  "blockName": "Evening",
                  "order": 1,
                  "items": [
                    { "itemId": "x1", "itemName": "Walk the dog", "type": "toggle", "toggleValue": true },
                    { "itemId": "x2", "itemName": "Glasses of water", "type": "counter", "counterValue": 4 }
                  ]
                },
                {
                  "blockId": "custom-b",
                  "blockName": "Morning",
                  "order": 0,
                  "items": [
                    { "itemId": "x3", "itemName": "Stretch", "type": "toggle", "toggleValue": false }
                  ]
                }
              ]
            }
            """);

        var items = TodayHabitsParser.Parse(doc.RootElement);

        Assert.Equal(3, items.Count);
        Assert.Equal("Morning", items[0].BlockName);
        Assert.Equal("custom-b", items[0].BlockId);
        Assert.Equal("x3", items[0].ItemId);
        Assert.Equal("Stretch", items[0].Name);
        Assert.Equal(TodayHabitsParser.Kind.Toggle, items[0].Kind);
        Assert.False(items[0].ToggleDone);
        Assert.Equal("Open", TodayHabitsParser.FormatStatus(items[0]));

        Assert.Equal("Walk the dog", items[1].Name);
        Assert.Equal("custom-a", items[1].BlockId);
        Assert.Equal("x1", items[1].ItemId);
        Assert.True(items[1].ToggleDone);
        Assert.Equal("Done", TodayHabitsParser.FormatStatus(items[1]));

        Assert.Equal("Glasses of water", items[2].Name);
        Assert.Equal("custom-a", items[2].BlockId);
        Assert.Equal("x2", items[2].ItemId);
        Assert.Equal(TodayHabitsParser.Kind.Counter, items[2].Kind);
        Assert.Equal(4, items[2].CounterValue);
        Assert.Equal("4", TodayHabitsParser.FormatStatus(items[2]));
    }

    [Fact]
    public void Parse_reads_discipline_nested_on_today_payload()
    {
        using var doc = JsonDocument.Parse("""
            {
              "discipline": {
                "blocks": [
                  {
                    "blockName": "Custom block",
                    "order": 0,
                    "items": [
                      { "itemName": "User-defined habit", "type": "toggle", "toggleValue": false }
                    ]
                  }
                ]
              }
            }
            """);

        var items = TodayHabitsParser.Parse(doc.RootElement);
        Assert.Single(items);
        Assert.Equal("User-defined habit", items[0].Name);
        Assert.Equal("Custom block", items[0].BlockName);
    }

    [Fact]
    public void Parse_does_not_invent_names_when_payload_missing()
    {
        Assert.Empty(TodayHabitsParser.Parse(null));
        using var empty = JsonDocument.Parse("""{ "blocks": [] }""");
        Assert.Empty(TodayHabitsParser.Parse(empty.RootElement));
        using var unnamed = JsonDocument.Parse("""
            { "blocks": [ { "items": [ { "itemId": "DietFollowed", "type": "toggle", "toggleValue": true } ] } ] }
            """);
        Assert.Empty(TodayHabitsParser.Parse(unnamed.RootElement));
    }

    [Fact]
    public void EnsureTodayHabits_adds_widget_without_wiping_existing_widgets()
    {
        using var saved = JsonDocument.Parse("""
            {
              "schemaVersion": 1,
              "revision": 4,
              "grid": { "columns": 12, "rowHeight": 120, "gap": 12 },
              "widgets": [
                { "instanceId": "clock-1", "type": "clock", "x": 0, "y": 0, "w": 4, "h": 2, "visible": true },
                { "instanceId": "today-1", "type": "today_top3", "x": 4, "y": 0, "w": 6, "h": 3, "visible": true },
                { "instanceId": "schedule-1", "type": "today_schedule", "x": 0, "y": 3, "w": 10, "h": 4, "visible": true }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureTodayHabits(saved.RootElement);
        Assert.True(ensured.TryGetProperty("widgets", out var widgets));
        Assert.Equal(4, widgets.GetArrayLength());
        Assert.Equal("clock", widgets[0].GetProperty("type").GetString());
        Assert.Equal("today_top3", widgets[1].GetProperty("type").GetString());
        Assert.Equal("today_schedule", widgets[2].GetProperty("type").GetString());
        Assert.Equal("today_habits", widgets[3].GetProperty("type").GetString());
        Assert.Equal(7, widgets[3].GetProperty("y").GetInt32());
        Assert.Equal("habits-1", widgets[3].GetProperty("instanceId").GetString());
        Assert.Equal(4, ensured.GetProperty("revision").GetInt32());
    }

    [Fact]
    public void EnsureMissingHomeWidgets_keeps_saved_widgets_and_gains_habits()
    {
        using var saved = JsonDocument.Parse("""
            {
              "revision": 9,
              "widgets": [
                { "instanceId": "clock-1", "type": "clock", "x": 0, "y": 0, "w": 4, "h": 2, "visible": true },
                { "instanceId": "schedule-1", "type": "today_schedule", "x": 0, "y": 2, "w": 10, "h": 4, "visible": true }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureMissingHomeWidgets(saved.RootElement);
        var widgets = ensured.GetProperty("widgets");
        Assert.Equal(5, widgets.GetArrayLength());
        Assert.Equal("clock-1", widgets[0].GetProperty("instanceId").GetString());
        Assert.Equal("schedule-1", widgets[1].GetProperty("instanceId").GetString());
        Assert.Equal("today_habits", widgets[2].GetProperty("type").GetString());
        Assert.Equal(6, widgets[2].GetProperty("y").GetInt32());
        Assert.Equal("current_mode", widgets[3].GetProperty("type").GetString());
        Assert.Equal(10, widgets[3].GetProperty("y").GetInt32());
        Assert.Equal("today_steps", widgets[4].GetProperty("type").GetString());
        Assert.Equal(14, widgets[4].GetProperty("y").GetInt32());
        Assert.Equal(9, ensured.GetProperty("revision").GetInt32());
    }

    [Fact]
    public void EnsureTodayHabits_is_noop_when_widget_already_present()
    {
        using var saved = JsonDocument.Parse("""
            {
              "widgets": [
                { "instanceId": "habits-custom", "type": "today_habits", "x": 2, "y": 1, "w": 8, "h": 3, "visible": false }
              ]
            }
            """);

        var ensured = LayoutWidgetEnsure.EnsureTodayHabits(saved.RootElement);
        var widgets = ensured.GetProperty("widgets");
        Assert.Equal(1, widgets.GetArrayLength());
        Assert.Equal("habits-custom", widgets[0].GetProperty("instanceId").GetString());
        Assert.False(widgets[0].GetProperty("visible").GetBoolean());
    }
}

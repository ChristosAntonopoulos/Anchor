using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// Surfaces today_schedule, today_habits, current_mode, and today_steps on an
/// existing layout without moving or removing the user's other widgets.
/// </summary>
internal static class LayoutWidgetEnsure
{
    public const string TodayScheduleType = "today_schedule";
    public const string TodayScheduleInstanceId = "schedule-1";
    public const string TodayHabitsType = "today_habits";
    public const string TodayHabitsInstanceId = "habits-1";
    public const string CurrentModeType = "current_mode";
    public const string CurrentModeInstanceId = "mode-1";
    public const string TodayStepsType = "today_steps";
    public const string TodayStepsInstanceId = "steps-1";

    public static JsonElement EnsureMissingHomeWidgets(JsonElement layout) =>
        EnsureTodaySteps(EnsureCurrentMode(EnsureTodayHabits(EnsureTodaySchedule(layout))));

    public static JsonElement EnsureTodaySchedule(JsonElement layout) =>
        EnsureWidget(layout, TodayScheduleType, TodayScheduleInstanceId, defaultWidth: 10, defaultHeight: 4);

    public static JsonElement EnsureTodayHabits(JsonElement layout) =>
        EnsureWidget(layout, TodayHabitsType, TodayHabitsInstanceId, defaultWidth: 10, defaultHeight: 4);

    public static JsonElement EnsureCurrentMode(JsonElement layout) =>
        EnsureWidget(layout, CurrentModeType, CurrentModeInstanceId, defaultWidth: 10, defaultHeight: 4);

    public static JsonElement EnsureTodaySteps(JsonElement layout) =>
        EnsureWidget(layout, TodayStepsType, TodayStepsInstanceId, defaultWidth: 6, defaultHeight: 2);

    private static JsonElement EnsureWidget(
        JsonElement layout,
        string typeName,
        string instanceId,
        int defaultWidth,
        int defaultHeight)
    {
        if (layout.ValueKind != JsonValueKind.Object)
            return layout.Clone();

        var existing = new List<JsonElement>();
        var hasType = false;
        var maxBottom = 0;
        var columns = 12;

        if (JsonUtil.TryObject(layout, "grid", out var grid) && JsonUtil.TryInt(grid, "columns", out var cols))
            columns = Math.Max(1, cols);

        if (JsonUtil.TryArray(layout, "widgets", out var widgets))
        {
            foreach (var w in JsonUtil.EnumerateArraySafe(widgets))
            {
                existing.Add(w.Clone());
                if (!JsonUtil.IsObject(w)) continue;
                var type = JsonUtil.TryString(w, "type");
                if (string.Equals(type, typeName, StringComparison.OrdinalIgnoreCase))
                    hasType = true;
                var y = JsonUtil.TryInt(w, "y", out var yv) ? yv : 0;
                var h = JsonUtil.TryInt(w, "h", out var hv) ? Math.Max(1, hv) : 1;
                maxBottom = Math.Max(maxBottom, Math.Max(0, y) + h);
            }
        }

        if (hasType)
            return layout.Clone();

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in layout.EnumerateObject())
            {
                if (prop.NameEquals("widgets")) continue;
                prop.WriteTo(writer);
            }

            writer.WritePropertyName("widgets");
            writer.WriteStartArray();
            foreach (var w in existing)
                w.WriteTo(writer);

            writer.WriteStartObject();
            writer.WriteString("instanceId", instanceId);
            writer.WriteString("type", typeName);
            writer.WriteNumber("x", 0);
            writer.WriteNumber("y", maxBottom);
            writer.WriteNumber("w", Math.Min(defaultWidth, columns));
            writer.WriteNumber("h", defaultHeight);
            writer.WriteBoolean("visible", true);
            writer.WriteNumber("refreshSec", 60);
            writer.WritePropertyName("settings");
            writer.WriteStartObject();
            writer.WriteEndObject();
            writer.WriteEndObject();

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        using var doc = JsonDocument.Parse(stream.ToArray());
        return doc.RootElement.Clone();
    }
}

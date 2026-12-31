using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// Surfaces the today_schedule widget on an existing layout without moving
/// or removing the user's other widgets.
/// </summary>
internal static class LayoutWidgetEnsure
{
    public const string TodayScheduleType = "today_schedule";
    public const string TodayScheduleInstanceId = "schedule-1";

    public static JsonElement EnsureTodaySchedule(JsonElement layout)
    {
        if (layout.ValueKind != JsonValueKind.Object)
            return layout.Clone();

        var existing = new List<JsonElement>();
        var hasSchedule = false;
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
                if (string.Equals(type, TodayScheduleType, StringComparison.OrdinalIgnoreCase))
                    hasSchedule = true;
                var y = JsonUtil.TryInt(w, "y", out var yv) ? yv : 0;
                var h = JsonUtil.TryInt(w, "h", out var hv) ? Math.Max(1, hv) : 1;
                maxBottom = Math.Max(maxBottom, Math.Max(0, y) + h);
            }
        }

        if (hasSchedule)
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
            writer.WriteString("instanceId", TodayScheduleInstanceId);
            writer.WriteString("type", TodayScheduleType);
            writer.WriteNumber("x", 0);
            writer.WriteNumber("y", maxBottom);
            writer.WriteNumber("w", Math.Min(10, columns));
            writer.WriteNumber("h", 4);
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

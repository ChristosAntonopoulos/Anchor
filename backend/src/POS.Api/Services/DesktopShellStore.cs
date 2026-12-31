using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Driver;
using POS.Core.Constants;

namespace POS.Api.Services;

/// <summary>
/// Server-driven desktop layout + shell-config (Mongo documents, one per user).
/// </summary>
public sealed class DesktopShellStore
{
    private const string LayoutCollection = "desktopLayouts";
    private const string ConfigCollection = "desktopShellConfigs";
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private readonly IMongoDatabase _database;

    public DesktopShellStore(IMongoDatabase database) => _database = database;

    public async Task<(JsonElement Layout, string ETag)> GetLayoutAsync(string userId, CancellationToken ct)
    {
        var doc = await Layouts().Find(ByUser(userId)).FirstOrDefaultAsync(ct);
        if (doc == null)
        {
            var fresh = DefaultLayout();
            await PutLayoutAsync(userId, fresh, expectedRevision: null, ct);
            doc = await Layouts().Find(ByUser(userId)).FirstOrDefaultAsync(ct);
        }

        var json = doc!["payload"].AsString;
        using var parsed = JsonDocument.Parse(json);
        var layout = parsed.RootElement.Clone();
        var etag = doc.GetValue("etag", "").AsString;
        if (string.IsNullOrEmpty(etag))
            etag = $"W/\"{doc.GetValue("revision", 0).ToInt32()}\"";

        var ensured = EnsureMissingDesktopWidgets(layout);
        if (!LayoutsEqual(layout, ensured))
        {
            var revision = doc.GetValue("revision", 0).ToInt32();
            var put = await PutLayoutAsync(userId, ensured, expectedRevision: revision, ct);
            if (put != null)
                return put.Value;
            return (ensured, etag);
        }

        return (layout, etag);
    }

    public async Task<(JsonElement Layout, string ETag)?> PutLayoutAsync(
        string userId,
        JsonElement layout,
        int? expectedRevision,
        CancellationToken ct)
    {
        var current = await Layouts().Find(ByUser(userId)).FirstOrDefaultAsync(ct);
        var currentRevision = current?.GetValue("revision", 0).ToInt32() ?? 0;
        if (expectedRevision is int expected && current != null && expected != currentRevision)
            return null;

        var nextRevision = currentRevision + 1;
        var mutable = layout.Clone();
        using var stream = new MemoryStream();
        await using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in mutable.EnumerateObject())
            {
                if (prop.NameEquals("revision") || prop.NameEquals("updatedAt") || prop.NameEquals("schemaVersion"))
                    continue;
                prop.WriteTo(writer);
            }

            writer.WriteNumber("schemaVersion",
                mutable.TryGetProperty("schemaVersion", out var sv) && sv.ValueKind == JsonValueKind.Number
                    ? sv.GetInt32()
                    : 1);
            writer.WriteNumber("revision", nextRevision);
            writer.WriteString("updatedAt", DateTime.UtcNow.ToString("O"));
            writer.WriteEndObject();
        }

        var payload = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        var etag = $"W/\"{nextRevision}\"";
        var bson = new BsonDocument
        {
            { "userId", userId },
            { "revision", nextRevision },
            { "etag", etag },
            { "updatedAt", DateTime.UtcNow },
            { "payload", payload }
        };

        await Layouts().ReplaceOneAsync(
            ByUser(userId),
            bson,
            new ReplaceOptions { IsUpsert = true },
            ct);

        using var doc = JsonDocument.Parse(payload);
        return (doc.RootElement.Clone(), etag);
    }

    public async Task<JsonElement> GetShellConfigAsync(string userId, CancellationToken ct)
    {
        var doc = await Configs().Find(ByUser(userId)).FirstOrDefaultAsync(ct);
        if (doc == null)
        {
            var fresh = DefaultShellConfig();
            await PutShellConfigAsync(userId, fresh, ct);
            using var parsed = JsonDocument.Parse(JsonSerializer.Serialize(fresh, JsonOpts));
            return parsed.RootElement.Clone();
        }

        // Re-normalize in memory so additive homeLayer/dock/launcher keys appear for older payloads.
        using var existing = JsonDocument.Parse(doc["payload"].AsString);
        return NormalizeShellConfig(existing.RootElement);
    }

    public async Task<JsonElement> PutShellConfigAsync(string userId, object config, CancellationToken ct)
    {
        var payload = config is JsonElement el
            ? el.GetRawText()
            : JsonSerializer.Serialize(config, JsonOpts);

        using var parsed = JsonDocument.Parse(payload);
        var normalized = NormalizeShellConfig(parsed.RootElement);
        var normalizedJson = normalized.GetRawText();
        var bson = new BsonDocument
        {
            { "userId", userId },
            { "updatedAt", DateTime.UtcNow },
            { "payload", normalizedJson }
        };
        await Configs().ReplaceOneAsync(ByUser(userId), bson, new ReplaceOptions { IsUpsert = true }, ct);
        return normalized;
    }

    private static JsonElement NormalizeShellConfig(JsonElement root)
    {
        var normalized = new Dictionary<string, object?>
        {
            ["startupDelaySec"] = root.TryGetProperty("startupDelaySec", out var s) && s.ValueKind == JsonValueKind.Number
                ? s.GetInt32()
                : 2,
            ["layoutPollSec"] = root.TryGetProperty("layoutPollSec", out var l) && l.ValueKind == JsonValueKind.Number
                ? l.GetInt32()
                : 60,
            ["idleSuspend"] = !root.TryGetProperty("idleSuspend", out var i) || i.ValueKind != JsonValueKind.False,
            ["logLevel"] = root.TryGetProperty("logLevel", out var ll) && ll.ValueKind == JsonValueKind.String
                ? ll.GetString() ?? "info"
                : "info",
            ["updateCheckMin"] = root.TryGetProperty("updateCheckMin", out var u) && u.ValueKind == JsonValueKind.Number
                ? u.GetInt32()
                : 60,
            ["homeLayer"] = MergeHomeLayer(root),
            ["dock"] = MergeDock(root),
            ["launcher"] = MergeLauncher(root)
        };

        // Preserve fullscreen/kiosk if present (legacy shell window mode).
        if (root.TryGetProperty("fullscreen", out var fs) && fs.ValueKind is JsonValueKind.True or JsonValueKind.False)
            normalized["fullscreen"] = fs.GetBoolean();
        if (root.TryGetProperty("kiosk", out var k) && k.ValueKind is JsonValueKind.True or JsonValueKind.False)
            normalized["kiosk"] = k.GetBoolean();

        var json = JsonSerializer.Serialize(normalized, JsonOpts);
        using var outDoc = JsonDocument.Parse(json);
        return outDoc.RootElement.Clone();
    }

    public static object WidgetRegistry() => new object[]
    {
        new
        {
            type = "clock",
            title = "Clock",
            minHostVersion = 1,
            defaultSize = new { w = 4, h = 2 },
            settingsSchema = new
            {
                type = "object",
                properties = new
                {
                    format24h = new { type = "boolean", @default = true },
                    showDate = new { type = "boolean", @default = true }
                }
            },
            dataSources = Array.Empty<string>()
        },
        new
        {
            type = "today_top3",
            title = "Today top 3",
            minHostVersion = 1,
            defaultSize = new { w = 6, h = 3 },
            settingsSchema = new
            {
                type = "object",
                properties = new { }
            },
            dataSources = new[] { "/api/Tasks/today" }
        },
        new
        {
            type = "today_schedule",
            title = "Today's schedule",
            minHostVersion = 1,
            defaultSize = new { w = 10, h = 4 },
            settingsSchema = new
            {
                type = "object",
                properties = new { }
            },
            dataSources = new[] { "/api/schedule", "/api/today" }
        },
        new
        {
            type = "today_habits",
            title = "Today's habits",
            minHostVersion = 1,
            defaultSize = new { w = 10, h = 4 },
            settingsSchema = new
            {
                type = "object",
                properties = new { }
            },
            dataSources = new[] { "/api/discipline" }
        },
        new
        {
            type = "current_mode",
            title = "Current mode",
            minHostVersion = 1,
            defaultSize = new { w = 10, h = 4 },
            settingsSchema = new
            {
                type = "object",
                properties = new { }
            },
            dataSources = new[] { "/api/today", "/api/schedule" }
        }
    };

    public static JsonElement DefaultLayout()
    {
        var json = """
        {
          "schemaVersion": 1,
          "revision": 0,
          "grid": { "columns": 12, "rowHeight": 120, "gap": 12 },
          "theme": { "background": "#0B0F14", "surface": "#151B24", "text": "#E8EEF7", "muted": "#8B98A8" },
          "widgets": [
            {
              "instanceId": "clock-1",
              "type": "clock",
              "x": 0, "y": 0, "w": 4, "h": 2,
              "visible": true,
              "settings": { "format24h": true, "showDate": true }
            },
            {
              "instanceId": "today-1",
              "type": "today_top3",
              "x": 4, "y": 0, "w": 6, "h": 3,
              "visible": true,
              "refreshSec": 120,
              "settings": {}
            },
            {
              "instanceId": "schedule-1",
              "type": "today_schedule",
              "x": 0, "y": 3, "w": 10, "h": 4,
              "visible": true,
              "refreshSec": 60,
              "settings": {}
            },
            {
              "instanceId": "habits-1",
              "type": "today_habits",
              "x": 0, "y": 7, "w": 10, "h": 4,
              "visible": true,
              "refreshSec": 60,
              "settings": {}
            },
            {
              "instanceId": "mode-1",
              "type": "current_mode",
              "x": 0, "y": 11, "w": 10, "h": 4,
              "visible": true,
              "refreshSec": 60,
              "settings": {}
            }
          ]
        }
        """;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static object DefaultShellConfig() => new
    {
        startupDelaySec = 2,
        layoutPollSec = 60,
        idleSuspend = true,
        logLevel = "info",
        updateCheckMin = 60,
        homeLayer = DefaultHomeLayer(),
        dock = DefaultDock(),
        launcher = DefaultLauncher()
    };

    private static object DefaultHomeLayer() => new
    {
        enabled = true,
        mode = "home",
        attach = "auto",
        fallback = "bottom",
        monitors = "primary",
        healthCheckSec = 30
    };

    private static object DefaultDock() => new
    {
        enabled = true,
        position = "bottom"
    };

    private static object DefaultLauncher() => new
    {
        enabled = false,
        hotkey = "Ctrl+Alt+Space"
    };

    private static object MergeHomeLayer(JsonElement root)
    {
        var src = root.TryGetProperty("homeLayer", out var hl) && hl.ValueKind == JsonValueKind.Object
            ? hl
            : default;
        return new
        {
            enabled = !TryBool(src, "enabled", out var en) || en,
            mode = TryString(src, "mode") ?? "home",
            attach = TryString(src, "attach") ?? "auto",
            fallback = TryString(src, "fallback") ?? "bottom",
            monitors = src.ValueKind == JsonValueKind.Object && src.TryGetProperty("monitors", out var m)
                ? JsonSerializer.Deserialize<object>(m.GetRawText())
                : "primary",
            healthCheckSec = TryInt(src, "healthCheckSec", out var h) ? Math.Clamp(h, 5, 300) : 30
        };
    }

    private static object MergeDock(JsonElement root)
    {
        var src = root.TryGetProperty("dock", out var d) && d.ValueKind == JsonValueKind.Object
            ? d
            : default;
        return new
        {
            enabled = !TryBool(src, "enabled", out var en) || en,
            position = TryString(src, "position") ?? "bottom"
        };
    }

    private static object MergeLauncher(JsonElement root)
    {
        var src = root.TryGetProperty("launcher", out var l) && l.ValueKind == JsonValueKind.Object
            ? l
            : default;
        return new
        {
            enabled = TryBool(src, "enabled", out var en) && en,
            hotkey = TryString(src, "hotkey") ?? "Ctrl+Alt+Space"
        };
    }

    private static bool TryBool(JsonElement el, string name, out bool value)
    {
        value = false;
        if (el.ValueKind != JsonValueKind.Object) return false;
        if (!el.TryGetProperty(name, out var p)) return false;
        if (p.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = p.GetBoolean();
            return true;
        }
        return false;
    }

    private static bool TryInt(JsonElement el, string name, out int value)
    {
        value = 0;
        if (el.ValueKind != JsonValueKind.Object) return false;
        if (!el.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Number) return false;
        value = p.GetInt32();
        return true;
    }

    private static string? TryString(JsonElement el, string name)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        if (!el.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.String) return null;
        return p.GetString();
    }

    /// <summary>
    /// Adds today_schedule, today_habits, and current_mode when a saved layout is missing them.
    /// Existing widgets keep their instance ids, positions, and settings.
    /// </summary>
    public static JsonElement EnsureMissingDesktopWidgets(JsonElement layout) =>
        EnsureCurrentModeWidget(EnsureTodayHabitsWidget(EnsureTodayScheduleWidget(layout)));

    /// <summary>
    /// Adds today_schedule when a saved layout does not already include it.
    /// Existing widgets keep their instance ids, positions, and settings.
    /// </summary>
    public static JsonElement EnsureTodayScheduleWidget(JsonElement layout) =>
        EnsureWidget(layout, "today_schedule", "schedule-1");

    /// <summary>
    /// Adds today_habits when a saved layout does not already include it.
    /// Existing widgets keep their instance ids, positions, and settings.
    /// </summary>
    public static JsonElement EnsureTodayHabitsWidget(JsonElement layout) =>
        EnsureWidget(layout, "today_habits", "habits-1");

    /// <summary>
    /// Adds current_mode when a saved layout does not already include it.
    /// Existing widgets keep their instance ids, positions, and settings.
    /// </summary>
    public static JsonElement EnsureCurrentModeWidget(JsonElement layout) =>
        EnsureWidget(layout, "current_mode", "mode-1");

    private static JsonElement EnsureWidget(JsonElement layout, string typeName, string instanceId)
    {
        if (layout.ValueKind != JsonValueKind.Object)
            return layout.Clone();

        var existing = new List<JsonElement>();
        var hasType = false;
        var maxBottom = 0;
        var columns = 12;

        if (layout.TryGetProperty("grid", out var grid)
            && grid.ValueKind == JsonValueKind.Object
            && grid.TryGetProperty("columns", out var cols)
            && cols.TryGetInt32(out var cv))
            columns = Math.Max(1, cv);

        if (layout.TryGetProperty("widgets", out var widgets) && widgets.ValueKind == JsonValueKind.Array)
        {
            foreach (var w in widgets.EnumerateArray())
            {
                existing.Add(w.Clone());
                if (w.ValueKind != JsonValueKind.Object) continue;
                if (w.TryGetProperty("type", out var type)
                    && type.ValueKind == JsonValueKind.String
                    && string.Equals(type.GetString(), typeName, StringComparison.OrdinalIgnoreCase))
                    hasType = true;
                var y = w.TryGetProperty("y", out var ye) && ye.TryGetInt32(out var yv) ? yv : 0;
                var h = w.TryGetProperty("h", out var he) && he.TryGetInt32(out var hv) ? Math.Max(1, hv) : 1;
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

    private static bool LayoutsEqual(JsonElement a, JsonElement b) =>
        string.Equals(a.GetRawText(), b.GetRawText(), StringComparison.Ordinal);

    private IMongoCollection<BsonDocument> Layouts() => _database.GetCollection<BsonDocument>(LayoutCollection);
    private IMongoCollection<BsonDocument> Configs() => _database.GetCollection<BsonDocument>(ConfigCollection);
    private static FilterDefinition<BsonDocument> ByUser(string userId) =>
        Builders<BsonDocument>.Filter.Eq("userId", string.IsNullOrWhiteSpace(userId) ? AppConstants.DefaultUserId : userId);
}

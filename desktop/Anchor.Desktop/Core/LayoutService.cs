using System.Text.Json;

namespace Anchor.Desktop.Core;

internal sealed class LayoutService
{
    private static string CachePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AnchorDesktop", "cache", "layout.json");

    private readonly ApiClient _api;
    private string? _etag;
    private int _revision;
    private JsonElement? _layout;

    public LayoutService(ApiClient api) => _api = api;

    public JsonElement? Current => _layout;

    public async Task<JsonElement> LoadAsync(CancellationToken ct = default)
    {
        var (status, body, etag) = await _api.GetRawAsync("desktop/layout", _etag, ct).ConfigureAwait(false);
        if (status == 304 && _layout != null)
            return _layout.Value;

        if (body != null && JsonUtil.IsObject(body.Value))
        {
            var ensured = LayoutWidgetEnsure.EnsureMissingHomeWidgets(body.Value);
            _layout = ensured;
            _etag = etag;
            if (JsonUtil.TryInt(body.Value, "revision", out var rev))
                _revision = rev;
            TryWriteCache(ensured.GetRawText());
            return ensured;
        }

        var cached = TryReadCache();
        if (cached != null)
        {
            var ensuredCache = LayoutWidgetEnsure.EnsureMissingHomeWidgets(cached.Value);
            _layout = ensuredCache;
            return ensuredCache;
        }

        var builtIn = BuiltInMinimal();
        _layout = builtIn;
        return builtIn;
    }

    public async Task StartPollingAsync(int pollSec, Func<JsonElement, Task> onChanged, CancellationToken ct)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(15, pollSec));
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(interval, ct).ConfigureAwait(false);
                var prev = _revision;
                var layout = await LoadAsync(ct).ConfigureAwait(false);
                if (JsonUtil.TryInt(layout, "revision", out var rev) && rev != prev)
                    await onChanged(layout).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { AppLog.Error("LayoutService poll", ex); }
        }
    }

    private static void TryWriteCache(string json)
    {
        try
        {
            var dir = Path.GetDirectoryName(CachePath)!;
            Directory.CreateDirectory(dir);
            File.WriteAllText(CachePath, json);
        }
        catch (Exception ex) { AppLog.Error("layout cache write", ex); }
    }

    private static JsonElement? TryReadCache()
    {
        try
        {
            if (!File.Exists(CachePath)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(CachePath));
            return doc.RootElement.ValueKind == JsonValueKind.Object ? doc.RootElement.Clone() : null;
        }
        catch (Exception ex)
        {
            AppLog.Error("layout cache read", ex);
            return null;
        }
    }

    private static JsonElement BuiltInMinimal()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "revision": 0,
          "grid": { "columns": 12, "rowHeight": 120, "gap": 12 },
          "theme": { "background": "#0B0F14", "surface": "#151B24", "text": "#E8EEF7", "muted": "#8B98A8" },
          "widgets": [
            { "instanceId": "clock-1", "type": "clock", "x": 0, "y": 0, "w": 4, "h": 2, "visible": true,
              "settings": { "format24h": true, "showDate": true } },
            { "instanceId": "today-1", "type": "today_top3", "x": 4, "y": 0, "w": 6, "h": 3, "visible": true,
              "refreshSec": 120, "settings": {} },
            { "instanceId": "schedule-1", "type": "today_schedule", "x": 0, "y": 3, "w": 10, "h": 4, "visible": true,
              "refreshSec": 60, "settings": {} },
            { "instanceId": "habits-1", "type": "today_habits", "x": 0, "y": 7, "w": 10, "h": 4, "visible": true,
              "refreshSec": 60, "settings": {} },
            { "instanceId": "mode-1", "type": "current_mode", "x": 0, "y": 11, "w": 10, "h": 4, "visible": true,
              "refreshSec": 60, "settings": {} },
            { "instanceId": "steps-1", "type": "today_steps", "x": 0, "y": 15, "w": 6, "h": 2, "visible": true,
              "refreshSec": 60, "settings": {} }
          ]
        }
        """;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}

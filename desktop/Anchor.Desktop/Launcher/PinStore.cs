using System.Text.Json;

namespace Anchor.Desktop.Launcher;

internal sealed class PinStore
{
    private static string CachePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AnchorDesktop", "cache", "pins.json");

    private readonly ApiClient _api;
    private string? _etag;
    private int _revision;
    private PinSetDto? _set;

    public PinStore(ApiClient api) => _api = api;

    public PinSetDto? Current => _set;
    public int Revision => _revision;

    public async Task<PinSetDto> LoadAsync(CancellationToken ct = default)
    {
        try
        {
            var (status, body, etag) = await _api.GetRawAsync("desktop/pins", _etag, ct).ConfigureAwait(false);
            if (status == 304 && _set != null)
                return _set;

            if (body != null && JsonUtil.IsObject(body.Value))
            {
                _set = Parse(body.Value);
                _etag = etag;
                _revision = _set.Revision;
                TryWriteCache(body.Value.GetRawText());
                return _set;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("PinStore.LoadAsync", ex);
        }

        var cached = TryReadCache();
        if (cached != null)
        {
            _set = cached;
            _revision = cached.Revision;
            return cached;
        }

        _set = BuiltInDefaults();
        return _set;
    }

    public async Task StartPollingAsync(int pollSec, Func<PinSetDto, Task> onChanged, CancellationToken ct)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(15, pollSec));
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(interval, ct).ConfigureAwait(false);
                var prev = _revision;
                var set = await LoadAsync(ct).ConfigureAwait(false);
                if (set.Revision != prev)
                    await onChanged(set).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { AppLog.Error("PinStore poll", ex); }
        }
    }

    public async Task<PinSetDto?> AppendAsync(PinDto pin, CancellationToken ct = default)
    {
        var body = ToJson(pin);
        var result = await _api.PostAsync("desktop/pins", body, ct).ConfigureAwait(false);
        if (result == null || !JsonUtil.IsObject(result.Value)) return null;
        _set = Parse(result.Value);
        _revision = _set.Revision;
        TryWriteCache(result.Value.GetRawText());
        return _set;
    }

    public async Task<PinSetDto?> DeleteAsync(string id, CancellationToken ct = default)
    {
        var result = await _api.DeleteAsync($"desktop/pins/{Uri.EscapeDataString(id)}", ct).ConfigureAwait(false);
        if (result == null || !JsonUtil.IsObject(result.Value)) return null;
        _set = Parse(result.Value);
        _revision = _set.Revision;
        TryWriteCache(result.Value.GetRawText());
        return _set;
    }

    public async Task<PinSetDto?> ReorderAsync(IReadOnlyList<string> ids, CancellationToken ct = default)
    {
        var result = await _api.PutAsync("desktop/pins/reorder", new { ids }, ct).ConfigureAwait(false);
        if (result == null || !JsonUtil.IsObject(result.Value)) return null;
        _set = Parse(result.Value);
        _revision = _set.Revision;
        TryWriteCache(result.Value.GetRawText());
        return _set;
    }

    public async Task<PinSetDto?> PatchAsync(string id, object patch, CancellationToken ct = default)
    {
        var result = await _api.PatchAsync($"desktop/pins/{Uri.EscapeDataString(id)}", patch, ct).ConfigureAwait(false);
        if (result == null || !JsonUtil.IsObject(result.Value)) return null;
        _set = Parse(result.Value);
        _revision = _set.Revision;
        TryWriteCache(result.Value.GetRawText());
        return _set;
    }

    private static PinSetDto Parse(JsonElement root)
    {
        var set = new PinSetDto();
        if (JsonUtil.TryInt(root, "schemaVersion", out var sv)) set.SchemaVersion = sv;
        if (JsonUtil.TryInt(root, "revision", out var rev)) set.Revision = rev;
        set.UpdatedAt = JsonUtil.TryString(root, "updatedAt") ?? "";
        if (JsonUtil.TryArray(root, "pins", out var pins))
        {
            foreach (var p in JsonUtil.EnumerateArraySafe(pins))
            {
                if (!JsonUtil.IsObject(p)) continue;
                set.Pins.Add(new PinDto
                {
                    Id = JsonUtil.TryString(p, "id") ?? Guid.NewGuid().ToString("N"),
                    Label = JsonUtil.TryString(p, "label") ?? "",
                    Kind = JsonUtil.TryString(p, "kind") ?? "exe",
                    Target = JsonUtil.TryString(p, "target") ?? "",
                    Args = JsonUtil.TryString(p, "args"),
                    WorkingDir = JsonUtil.TryString(p, "workingDir"),
                    IconPath = JsonUtil.TryString(p, "iconPath"),
                    IconIndex = JsonUtil.TryInt(p, "iconIndex", out var ii) ? ii : null,
                    Order = JsonUtil.TryInt(p, "order", out var o) ? o : 0,
                    Monitor = JsonUtil.TryString(p, "monitor"),
                    AddedBy = JsonUtil.TryString(p, "addedBy") ?? "user",
                    Missing = JsonUtil.TryBool(p, "missing", out var m) && m
                });
            }
        }
        set.Pins = set.Pins.OrderBy(p => p.Order).ToList();
        return set;
    }

    private static object ToJson(PinDto pin) => new
    {
        id = pin.Id,
        label = pin.Label,
        kind = pin.Kind,
        target = pin.Target,
        args = pin.Args,
        workingDir = pin.WorkingDir,
        iconPath = pin.IconPath,
        iconIndex = pin.IconIndex,
        order = pin.Order,
        monitor = pin.Monitor,
        addedBy = pin.AddedBy,
        missing = pin.Missing
    };

    public static PinSetDto BuiltInDefaults() => new()
    {
        SchemaVersion = 1,
        Revision = 0,
        Pins =
        {
            new PinDto
            {
                Id = "cmd",
                Label = "Command Prompt",
                Kind = "exe",
                Target = @"%SystemRoot%\System32\cmd.exe",
                Order = 0,
                AddedBy = "default"
            },
            new PinDto
            {
                Id = "chrome",
                Label = "Google Chrome",
                Kind = "exe",
                Target = "chrome",
                Order = 1,
                AddedBy = "default"
            }
        }
    };

    private static void TryWriteCache(string json)
    {
        try
        {
            var dir = Path.GetDirectoryName(CachePath)!;
            Directory.CreateDirectory(dir);
            File.WriteAllText(CachePath, json);
        }
        catch (Exception ex) { AppLog.Error("pins cache write", ex); }
    }

    private static PinSetDto? TryReadCache()
    {
        try
        {
            if (!File.Exists(CachePath)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(CachePath));
            return doc.RootElement.ValueKind == JsonValueKind.Object ? Parse(doc.RootElement) : null;
        }
        catch (Exception ex)
        {
            AppLog.Error("pins cache read", ex);
            return null;
        }
    }
}

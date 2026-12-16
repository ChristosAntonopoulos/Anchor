using System.Collections.Concurrent;
using System.Text.Json;

namespace Anchor.Desktop;

internal sealed class UsageBuffer
{
    private readonly ConcurrentDictionary<string, (string Category, double Seconds)> _live = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _offlinePath;
    private readonly object _fileLock = new();

    public UsageBuffer()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AnchorDesktop");
        Directory.CreateDirectory(dir);
        _offlinePath = Path.Combine(dir, "usage-offline.json");
    }

    public void Add(string key, string category, double seconds)
    {
        if (string.IsNullOrWhiteSpace(key) || seconds <= 0) return;
        _live.AddOrUpdate(
            key.Trim().ToLowerInvariant(),
            _ => (category, seconds),
            (_, existing) => (string.IsNullOrWhiteSpace(category) ? existing.Category : category, existing.Seconds + seconds));
    }

    public List<object> DrainLive()
    {
        var items = new List<object>();
        foreach (var key in _live.Keys.ToList())
        {
            if (_live.TryRemove(key, out var row) && row.Seconds > 0)
            {
                items.Add(new { key, category = row.Category, seconds = Math.Round(row.Seconds, 1) });
            }
        }

        return items;
    }

    public void PersistOffline(IEnumerable<object> items)
    {
        lock (_fileLock)
        {
            var existing = LoadOfflineUnlocked();
            foreach (var item in items)
            {
                var json = JsonSerializer.Serialize(item);
                var row = JsonSerializer.Deserialize<Dictionary<string, object?>>(json);
                if (row != null) existing.Add(row);
            }

            File.WriteAllText(_offlinePath, JsonSerializer.Serialize(existing));
        }
    }

    public List<Dictionary<string, object?>> TakeOffline()
    {
        lock (_fileLock)
        {
            var items = LoadOfflineUnlocked();
            if (File.Exists(_offlinePath)) File.Delete(_offlinePath);
            return items;
        }
    }

    private List<Dictionary<string, object?>> LoadOfflineUnlocked()
    {
        try
        {
            if (!File.Exists(_offlinePath)) return new();
            var json = File.ReadAllText(_offlinePath);
            return JsonSerializer.Deserialize<List<Dictionary<string, object?>>>(json) ?? new();
        }
        catch
        {
            return new();
        }
    }
}

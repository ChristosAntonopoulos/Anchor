using System.Text.Json;
using MongoDB.Bson;
using MongoDB.Driver;
using POS.Core.Constants;

namespace POS.Api.Services;

/// <summary>Per-user desktop pin set (Mongo), seeded with cmd + Chrome defaults.</summary>
public sealed class DesktopPinsStore
{
    private const string CollectionName = "desktopPins";
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private readonly IMongoDatabase _database;

    public DesktopPinsStore(IMongoDatabase database) => _database = database;

    public async Task<(JsonElement Set, string ETag)> GetAsync(string userId, CancellationToken ct)
    {
        var doc = await Pins().Find(ByUser(userId)).FirstOrDefaultAsync(ct);
        if (doc == null)
        {
            await PutAsync(userId, DefaultPinSet(), expectedRevision: null, ct);
            doc = await Pins().Find(ByUser(userId)).FirstOrDefaultAsync(ct);
        }

        var json = doc!["payload"].AsString;
        using var parsed = JsonDocument.Parse(json);
        var etag = doc.GetValue("etag", "").AsString;
        if (string.IsNullOrEmpty(etag))
            etag = $"W/\"{doc.GetValue("revision", 0).ToInt32()}\"";
        return (parsed.RootElement.Clone(), etag);
    }

    public async Task<(JsonElement Set, string ETag)?> PutAsync(
        string userId,
        JsonElement body,
        int? expectedRevision,
        CancellationToken ct)
    {
        var current = await Pins().Find(ByUser(userId)).FirstOrDefaultAsync(ct);
        var currentRevision = current?.GetValue("revision", 0).ToInt32() ?? 0;
        if (expectedRevision is int expected && current != null && expected != currentRevision)
            return null;

        var nextRevision = currentRevision + 1;
        var pins = NormalizePins(body, nextRevision);
        return await PersistAsync(userId, pins, nextRevision, ct);
    }

    public async Task<(JsonElement Set, string ETag)> AppendAsync(
        string userId,
        JsonElement pinBody,
        CancellationToken ct)
    {
        var (current, _) = await GetAsync(userId, ct);
        var pins = new List<Dictionary<string, object?>>();
        if (current.TryGetProperty("pins", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var p in arr.EnumerateArray())
                pins.Add(PinToDict(p));
        }

        var nextOrder = pins.Count == 0 ? 0 : pins.Max(p => Convert.ToInt32(p.GetValueOrDefault("order") ?? 0)) + 1;
        var pin = PinToDict(pinBody);
        if (string.IsNullOrWhiteSpace(pin.GetValueOrDefault("id") as string))
            pin["id"] = Guid.NewGuid().ToString("N");
        pin["order"] = pin.ContainsKey("order") && pin["order"] != null ? pin["order"] : nextOrder;
        if (string.IsNullOrWhiteSpace(pin.GetValueOrDefault("addedBy") as string))
            pin["addedBy"] = "user";
        pins.Add(pin);

        var currentRevision = current.TryGetProperty("revision", out var r) && r.ValueKind == JsonValueKind.Number
            ? r.GetInt32()
            : 0;
        var nextRevision = currentRevision + 1;
        var set = BuildSet(pins, nextRevision);
        return await PersistAsync(userId, set, nextRevision, ct);
    }

    public async Task<(JsonElement Set, string ETag)?> PatchAsync(
        string userId,
        string id,
        JsonElement patch,
        CancellationToken ct)
    {
        var (current, _) = await GetAsync(userId, ct);
        if (!current.TryGetProperty("pins", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return null;

        var pins = new List<Dictionary<string, object?>>();
        var found = false;
        foreach (var p in arr.EnumerateArray())
        {
            var dict = PinToDict(p);
            if (string.Equals(dict.GetValueOrDefault("id") as string, id, StringComparison.OrdinalIgnoreCase))
            {
                found = true;
                foreach (var prop in patch.EnumerateObject())
                {
                    if (prop.NameEquals("id")) continue;
                    dict[prop.Name] = JsonElementToObject(prop.Value);
                }
            }
            pins.Add(dict);
        }

        if (!found) return null;

        var currentRevision = current.TryGetProperty("revision", out var r) && r.ValueKind == JsonValueKind.Number
            ? r.GetInt32()
            : 0;
        var nextRevision = currentRevision + 1;
        var set = BuildSet(pins, nextRevision);
        return await PersistAsync(userId, set, nextRevision, ct);
    }

    public async Task<(JsonElement Set, string ETag)?> DeleteAsync(
        string userId,
        string id,
        CancellationToken ct)
    {
        var (current, _) = await GetAsync(userId, ct);
        if (!current.TryGetProperty("pins", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return null;

        var pins = new List<Dictionary<string, object?>>();
        var found = false;
        foreach (var p in arr.EnumerateArray())
        {
            var dict = PinToDict(p);
            if (string.Equals(dict.GetValueOrDefault("id") as string, id, StringComparison.OrdinalIgnoreCase))
            {
                found = true;
                continue;
            }
            pins.Add(dict);
        }

        if (!found) return null;

        // Re-normalize order
        for (var i = 0; i < pins.Count; i++)
            pins[i]["order"] = i;

        var currentRevision = current.TryGetProperty("revision", out var r) && r.ValueKind == JsonValueKind.Number
            ? r.GetInt32()
            : 0;
        var nextRevision = currentRevision + 1;
        var set = BuildSet(pins, nextRevision);
        return await PersistAsync(userId, set, nextRevision, ct);
    }

    public async Task<(JsonElement Set, string ETag)?> ReorderAsync(
        string userId,
        IReadOnlyList<string> ids,
        CancellationToken ct)
    {
        var (current, _) = await GetAsync(userId, ct);
        if (!current.TryGetProperty("pins", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return null;

        var byId = new Dictionary<string, Dictionary<string, object?>>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in arr.EnumerateArray())
        {
            var dict = PinToDict(p);
            var pid = dict.GetValueOrDefault("id") as string;
            if (!string.IsNullOrWhiteSpace(pid))
                byId[pid!] = dict;
        }

        var pins = new List<Dictionary<string, object?>>();
        var order = 0;
        foreach (var id in ids)
        {
            if (!byId.TryGetValue(id, out var pin)) continue;
            pin["order"] = order++;
            pins.Add(pin);
            byId.Remove(id);
        }

        // Append any pins not listed, keeping relative order
        foreach (var leftover in byId.Values.OrderBy(p => Convert.ToInt32(p.GetValueOrDefault("order") ?? 0)))
        {
            leftover["order"] = order++;
            pins.Add(leftover);
        }

        var currentRevision = current.TryGetProperty("revision", out var r) && r.ValueKind == JsonValueKind.Number
            ? r.GetInt32()
            : 0;
        var nextRevision = currentRevision + 1;
        var set = BuildSet(pins, nextRevision);
        return await PersistAsync(userId, set, nextRevision, ct);
    }

    private async Task<(JsonElement Set, string ETag)> PersistAsync(
        string userId,
        object set,
        int revision,
        CancellationToken ct)
    {
        var payload = set is JsonElement el
            ? el.GetRawText()
            : JsonSerializer.Serialize(set, JsonOpts);
        // Ensure revision/updatedAt in payload
        using var parsed = JsonDocument.Parse(payload);
        var pinsList = new List<object>();
        if (parsed.RootElement.TryGetProperty("pins", out var pinsArr) && pinsArr.ValueKind == JsonValueKind.Array)
        {
            foreach (var p in pinsArr.EnumerateArray())
                pinsList.Add(JsonSerializer.Deserialize<object>(p.GetRawText())!);
        }

        var normalized = new Dictionary<string, object?>
        {
            ["schemaVersion"] = 1,
            ["revision"] = revision,
            ["updatedAt"] = DateTime.UtcNow.ToString("O"),
            ["pins"] = pinsList
        };
        var normalizedJson = JsonSerializer.Serialize(normalized, JsonOpts);
        var etag = $"W/\"{revision}\"";
        var bson = new BsonDocument
        {
            { "userId", userId },
            { "revision", revision },
            { "etag", etag },
            { "updatedAt", DateTime.UtcNow },
            { "payload", normalizedJson }
        };
        await Pins().ReplaceOneAsync(ByUser(userId), bson, new ReplaceOptions { IsUpsert = true }, ct);
        using var outDoc = JsonDocument.Parse(normalizedJson);
        return (outDoc.RootElement.Clone(), etag);
    }

    private static Dictionary<string, object?> NormalizePins(JsonElement body, int revision)
    {
        var pins = new List<Dictionary<string, object?>>();
        if (body.TryGetProperty("pins", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            var i = 0;
            foreach (var p in arr.EnumerateArray())
            {
                var dict = PinToDict(p);
                if (string.IsNullOrWhiteSpace(dict.GetValueOrDefault("id") as string))
                    dict["id"] = Guid.NewGuid().ToString("N");
                if (!dict.ContainsKey("order") || dict["order"] == null)
                    dict["order"] = i;
                if (string.IsNullOrWhiteSpace(dict.GetValueOrDefault("addedBy") as string))
                    dict["addedBy"] = "user";
                pins.Add(dict);
                i++;
            }
        }

        return BuildSet(pins, revision);
    }

    private static Dictionary<string, object?> BuildSet(List<Dictionary<string, object?>> pins, int revision) => new()
    {
        ["schemaVersion"] = 1,
        ["revision"] = revision,
        ["updatedAt"] = DateTime.UtcNow.ToString("O"),
        ["pins"] = pins
    };

    private static Dictionary<string, object?> PinToDict(JsonElement p)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (p.ValueKind != JsonValueKind.Object) return dict;
        foreach (var prop in p.EnumerateObject())
            dict[prop.Name] = JsonElementToObject(prop.Value);
        return dict;
    }

    private static object? JsonElementToObject(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.String => el.GetString(),
        JsonValueKind.Number => el.TryGetInt64(out var l) ? l : el.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        JsonValueKind.Array => el.EnumerateArray().Select(JsonElementToObject).ToList(),
        JsonValueKind.Object => el.EnumerateObject()
            .ToDictionary(p => p.Name, p => JsonElementToObject(p.Value), StringComparer.OrdinalIgnoreCase),
        _ => el.GetRawText()
    };

    public static JsonElement DefaultPinSet()
    {
        var json = """
        {
          "schemaVersion": 1,
          "revision": 0,
          "updatedAt": "",
          "pins": [
            {
              "id": "cmd",
              "label": "Command Prompt",
              "kind": "exe",
              "target": "%SystemRoot%\\System32\\cmd.exe",
              "order": 0,
              "addedBy": "default"
            },
            {
              "id": "chrome",
              "label": "Google Chrome",
              "kind": "exe",
              "target": "chrome",
              "order": 1,
              "addedBy": "default"
            }
          ]
        }
        """;
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private IMongoCollection<BsonDocument> Pins() => _database.GetCollection<BsonDocument>(CollectionName);
    private static FilterDefinition<BsonDocument> ByUser(string userId) =>
        Builders<BsonDocument>.Filter.Eq("userId", string.IsNullOrWhiteSpace(userId) ? AppConstants.DefaultUserId : userId);
}

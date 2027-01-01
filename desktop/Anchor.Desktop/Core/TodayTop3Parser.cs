using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// Parse of GET /api/Tasks/today. Titles, ids, rank, and completed come only
/// from the payload. Ids are kept so an open row can POST complete.
/// </summary>
internal static class TodayTop3Parser
{
    public readonly record struct Item(
        string Id,
        string Title,
        int Rank,
        bool Done);

    public static IReadOnlyList<Item> Parse(JsonElement? data)
    {
        if (data == null) return Array.Empty<Item>();

        var items = new List<Item>();
        if (data.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in JsonUtil.EnumerateArraySafe(data.Value))
                TryAdd(el, items);
        }
        else if (JsonUtil.IsObject(data.Value) && JsonUtil.TryArray(data.Value, "items", out var arr))
        {
            foreach (var el in JsonUtil.EnumerateArraySafe(arr))
                TryAdd(el, items);
        }

        return items;
    }

    public static IReadOnlyList<Item> Top3(IReadOnlyList<Item> items) =>
        items.OrderBy(i => i.Rank).Take(3).ToList();

    private static void TryAdd(JsonElement el, List<Item> items)
    {
        if (!JsonUtil.IsObject(el)) return;
        var id = JsonUtil.TryString(el, "id") ?? string.Empty;
        var title = JsonUtil.TryString(el, "title") ?? "Untitled";
        var rank = JsonUtil.TryInt(el, "focusRank", out var fr) ? fr : 99;
        var done = JsonUtil.TryBool(el, "completed", out var c) && c;
        items.Add(new Item(id, title, rank, done));
    }
}

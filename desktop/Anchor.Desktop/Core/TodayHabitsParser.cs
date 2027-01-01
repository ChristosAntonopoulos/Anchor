using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// Parse of GET /api/discipline, or the discipline object on GET /api/today.
/// Item names, itemId, and blockId come only from the payload.
/// </summary>
internal static class TodayHabitsParser
{
    public enum Kind { Toggle, Counter }

    public readonly record struct Item(
        string BlockName,
        string Name,
        Kind Kind,
        bool ToggleDone,
        int CounterValue,
        string BlockId = "",
        string ItemId = "");

    public static IReadOnlyList<Item> Parse(JsonElement? data)
    {
        if (data == null) return Array.Empty<Item>();
        if (!TryBlocks(data.Value, out var blocks))
            return Array.Empty<Item>();

        var ordered = new List<(int Order, int Index, JsonElement Block)>();
        var index = 0;
        foreach (var block in JsonUtil.EnumerateArraySafe(blocks))
        {
            ordered.Add((ReadOrder(block), index, block));
            index++;
        }

        var items = new List<Item>();
        foreach (var entry in ordered.OrderBy(b => b.Order).ThenBy(b => b.Index))
        {
            if (!JsonUtil.IsObject(entry.Block)) continue;
            var blockName = JsonUtil.TryString(entry.Block, "blockName") ?? string.Empty;
            var blockId = JsonUtil.TryString(entry.Block, "blockId") ?? string.Empty;
            if (!JsonUtil.TryArray(entry.Block, "items", out var blockItems)) continue;
            foreach (var el in JsonUtil.EnumerateArraySafe(blockItems))
            {
                if (!TryReadItem(el, blockName, blockId, out var item)) continue;
                items.Add(item);
            }
        }

        return items;
    }

    public static string FormatStatus(Item item) =>
        item.Kind == Kind.Counter
            ? item.CounterValue.ToString()
            : item.ToggleDone ? "Done" : "Open";

    private static bool TryBlocks(JsonElement root, out JsonElement blocks)
    {
        blocks = default;
        if (JsonUtil.IsArray(root))
        {
            blocks = root;
            return true;
        }

        if (!JsonUtil.IsObject(root)) return false;

        if (JsonUtil.TryArray(root, "blocks", out blocks))
            return true;

        if (JsonUtil.TryObject(root, "discipline", out var discipline)
            && JsonUtil.TryArray(discipline, "blocks", out blocks))
            return true;

        return false;
    }

    private static int ReadOrder(JsonElement block)
    {
        if (!JsonUtil.IsObject(block)) return int.MaxValue;
        return JsonUtil.TryInt(block, "order", out var order) ? order : int.MaxValue;
    }

    private static bool TryReadItem(JsonElement el, string blockName, string blockId, out Item item)
    {
        item = default;
        if (!JsonUtil.IsObject(el)) return false;

        var name = JsonUtil.TryString(el, "itemName")
            ?? JsonUtil.TryString(el, "name")
            ?? JsonUtil.TryString(el, "title");
        if (string.IsNullOrWhiteSpace(name))
            return false;

        var itemId = JsonUtil.TryString(el, "itemId") ?? string.Empty;
        var kind = ReadKind(el);
        var toggleDone = JsonUtil.TryBool(el, "toggleValue", out var toggled) && toggled;
        var counter = JsonUtil.TryInt(el, "counterValue", out var value) ? value : 0;
        item = new Item(blockName, name.Trim(), kind, toggleDone, counter, blockId.Trim(), itemId.Trim());
        return true;
    }

    private static Kind ReadKind(JsonElement el)
    {
        var type = JsonUtil.TryString(el, "type");
        if (!string.IsNullOrWhiteSpace(type))
        {
            if (type.Equals("counter", StringComparison.OrdinalIgnoreCase)
                || type.Equals("1", StringComparison.Ordinal))
                return Kind.Counter;
            return Kind.Toggle;
        }

        if (JsonUtil.TryInt(el, "type", out var numeric))
            return numeric == 1 ? Kind.Counter : Kind.Toggle;

        if (JsonUtil.TryProp(el, "counterValue", out var counter)
            && counter.ValueKind == JsonValueKind.Number
            && (!JsonUtil.TryProp(el, "toggleValue", out var toggle)
                || toggle.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined))
            return Kind.Counter;

        return Kind.Toggle;
    }
}

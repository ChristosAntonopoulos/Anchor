using System.Globalization;
using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>Read-only parse of GET /api/schedule and GET /api/today currentBlock.</summary>
internal static class TodayScheduleParser
{
    public readonly record struct Block(
        string Id,
        string Title,
        string StartTime,
        string EndTime,
        bool Skipped);

    public static IReadOnlyList<Block> ParseSchedule(JsonElement? data)
    {
        if (data == null) return Array.Empty<Block>();
        var root = data.Value;
        JsonElement array;
        if (JsonUtil.IsArray(root))
            array = root;
        else if (JsonUtil.IsObject(root) && JsonUtil.TryArray(root, "items", out var items))
            array = items;
        else if (JsonUtil.IsObject(root) && JsonUtil.TryArray(root, "blocks", out var blocks))
            array = blocks;
        else
            return Array.Empty<Block>();

        var list = new List<Block>();
        foreach (var el in JsonUtil.EnumerateArraySafe(array))
        {
            if (!TryReadBlock(el, out var block)) continue;
            list.Add(block);
        }

        return list
            .OrderBy(b => ParseMinutes(b.StartTime) ?? int.MaxValue)
            .ThenBy(b => b.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static Block? ParseCurrentBlock(JsonElement? today)
    {
        if (today == null || !JsonUtil.IsObject(today.Value)) return null;
        if (!JsonUtil.TryObject(today.Value, "currentBlock", out var current)) return null;
        if (!TryReadBlock(current, out var block)) return null;
        if (string.IsNullOrWhiteSpace(block.Id)
            && string.IsNullOrWhiteSpace(block.Title)
            && string.IsNullOrWhiteSpace(block.StartTime)
            && string.IsNullOrWhiteSpace(block.EndTime))
            return null;
        return block;
    }

    public static bool IsCurrent(Block block, Block? currentFromToday)
    {
        if (currentFromToday is not { } current) return false;
        if (!string.IsNullOrWhiteSpace(current.Id) && !string.IsNullOrWhiteSpace(block.Id))
            return string.Equals(block.Id, current.Id, StringComparison.OrdinalIgnoreCase);

        return string.Equals(block.Title, current.Title, StringComparison.OrdinalIgnoreCase)
            && string.Equals(NormalizeTime(block.StartTime), NormalizeTime(current.StartTime), StringComparison.Ordinal)
            && string.Equals(NormalizeTime(block.EndTime), NormalizeTime(current.EndTime), StringComparison.Ordinal);
    }

    public static string FormatRange(string startTime, string endTime)
    {
        var start = NormalizeTime(startTime);
        var end = NormalizeTime(endTime);
        if (string.IsNullOrEmpty(start) && string.IsNullOrEmpty(end)) return string.Empty;
        if (string.IsNullOrEmpty(end)) return start;
        if (string.IsNullOrEmpty(start)) return end;
        return $"{start}–{end}";
    }

    private static bool TryReadBlock(JsonElement el, out Block block)
    {
        block = default;
        if (!JsonUtil.IsObject(el)) return false;
        var title = JsonUtil.TryString(el, "title") ?? string.Empty;
        var start = JsonUtil.TryString(el, "startTime") ?? string.Empty;
        var end = JsonUtil.TryString(el, "endTime") ?? string.Empty;
        var id = JsonUtil.TryString(el, "id") ?? string.Empty;
        var skipped = JsonUtil.TryBool(el, "skipped", out var s) && s;
        if (string.IsNullOrWhiteSpace(title)
            && string.IsNullOrWhiteSpace(start)
            && string.IsNullOrWhiteSpace(end)
            && string.IsNullOrWhiteSpace(id))
            return false;
        block = new Block(id, string.IsNullOrWhiteSpace(title) ? "Untitled" : title, start, end, skipped);
        return true;
    }

    internal static string NormalizeTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var trimmed = value.Trim();
        if (TimeSpan.TryParse(trimmed, CultureInfo.InvariantCulture, out var span))
            return span.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        if (trimmed.Length >= 5 && trimmed[2] == ':')
            return trimmed[..5];
        return trimmed;
    }

    private static int? ParseMinutes(string? value)
    {
        var normalized = NormalizeTime(value);
        if (TimeSpan.TryParse(normalized, CultureInfo.InvariantCulture, out var span))
            return (int)span.TotalMinutes;
        return null;
    }
}

using System.Globalization;
using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>Parse of GET /api/schedule and GET /api/today currentBlock.</summary>
internal static class TodayScheduleParser
{
    public readonly record struct ChecklistItem(
        string Id,
        string Title,
        int DurationMinutes,
        bool Completed,
        int Order);

    public readonly record struct Block(
        string Id,
        string Title,
        string StartTime,
        string EndTime,
        bool Skipped,
        IReadOnlyList<ChecklistItem> ChecklistItems);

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
        var checklist = ParseChecklist(el);
        if (string.IsNullOrWhiteSpace(title)
            && string.IsNullOrWhiteSpace(start)
            && string.IsNullOrWhiteSpace(end)
            && string.IsNullOrWhiteSpace(id))
            return false;
        block = new Block(
            id,
            string.IsNullOrWhiteSpace(title) ? "Untitled" : title,
            start,
            end,
            skipped,
            checklist);
        return true;
    }

    internal static IReadOnlyList<ChecklistItem> ParseChecklist(JsonElement block)
    {
        if (!JsonUtil.TryArray(block, "checklistItems", out var array))
            return Array.Empty<ChecklistItem>();

        var list = new List<ChecklistItem>();
        var index = 0;
        foreach (var el in JsonUtil.EnumerateArraySafe(array))
        {
            index++;
            if (!TryReadChecklistItem(el, index, out var item)) continue;
            list.Add(item);
        }

        return list
            .OrderBy(i => i.Order)
            .ThenBy(i => i.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool TryReadChecklistItem(JsonElement el, int fallbackOrder, out ChecklistItem item)
    {
        item = default;
        if (!JsonUtil.IsObject(el)) return false;
        var id = JsonUtil.TryString(el, "id") ?? string.Empty;
        var title = JsonUtil.TryString(el, "title") ?? string.Empty;
        var duration = JsonUtil.TryInt(el, "durationMinutes", out var minutes) ? minutes : 0;
        var completed = JsonUtil.TryBool(el, "completed", out var done) && done;
        var order = JsonUtil.TryInt(el, "order", out var o) ? o : fallbackOrder;
        if (string.IsNullOrWhiteSpace(id) && string.IsNullOrWhiteSpace(title))
            return false;
        item = new ChecklistItem(
            id,
            string.IsNullOrWhiteSpace(title) ? "Untitled" : title,
            duration,
            completed,
            order);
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

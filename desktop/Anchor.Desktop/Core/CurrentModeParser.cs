using System.Globalization;
using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// Read-only parse of GET /api/today currentBlock and the next block from GET /api/schedule.
/// Titles and times come only from the payload.
/// </summary>
internal static class CurrentModeParser
{
    public readonly record struct ModeBlock(
        string Id,
        string Title,
        string StartTime,
        string EndTime,
        string EntryAction,
        bool Skipped);

    public static ModeBlock? ParseCurrent(JsonElement? today)
    {
        if (today == null || !JsonUtil.IsObject(today.Value)) return null;
        if (!JsonUtil.TryObject(today.Value, "currentBlock", out var current)) return null;
        if (!TryReadBlock(current, out var block)) return null;
        return block;
    }

    public static ModeBlock? ParseNext(JsonElement? schedule, ModeBlock? current, TimeSpan? now = null)
    {
        var blocks = ParseSchedule(schedule);
        if (blocks.Count == 0) return null;

        if (current is { } cur)
        {
            var passedCurrent = false;
            foreach (var block in blocks)
            {
                if (block.Skipped) continue;
                if (IsSame(block, cur))
                {
                    passedCurrent = true;
                    continue;
                }

                if (StartsAtOrAfterCurrent(block, cur))
                    return block;

                if (passedCurrent)
                    return block;
            }

            return null;
        }

        foreach (var block in blocks)
        {
            if (block.Skipped) continue;
            if (now is TimeSpan n && HasEnded(block, n)) continue;
            return block;
        }

        return null;
    }

    public static IReadOnlyList<ModeBlock> ParseSchedule(JsonElement? data)
    {
        if (data == null) return Array.Empty<ModeBlock>();
        var root = data.Value;
        JsonElement array;
        if (JsonUtil.IsArray(root))
            array = root;
        else if (JsonUtil.IsObject(root) && JsonUtil.TryArray(root, "items", out var items))
            array = items;
        else if (JsonUtil.IsObject(root) && JsonUtil.TryArray(root, "blocks", out var blocks))
            array = blocks;
        else
            return Array.Empty<ModeBlock>();

        var list = new List<ModeBlock>();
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

    public static string FormatRange(string startTime, string endTime) =>
        TodayScheduleParser.FormatRange(startTime, endTime);

    public static bool IsSame(ModeBlock block, ModeBlock current)
    {
        if (!string.IsNullOrWhiteSpace(current.Id) && !string.IsNullOrWhiteSpace(block.Id))
            return string.Equals(block.Id, current.Id, StringComparison.OrdinalIgnoreCase);

        return string.Equals(block.Title, current.Title, StringComparison.OrdinalIgnoreCase)
            && string.Equals(TodayScheduleParser.NormalizeTime(block.StartTime), TodayScheduleParser.NormalizeTime(current.StartTime), StringComparison.Ordinal)
            && string.Equals(TodayScheduleParser.NormalizeTime(block.EndTime), TodayScheduleParser.NormalizeTime(current.EndTime), StringComparison.Ordinal);
    }

    private static bool StartsAtOrAfterCurrent(ModeBlock block, ModeBlock current)
    {
        var start = ParseMinutes(block.StartTime);
        var currentEnd = ParseMinutes(current.EndTime);
        if (start is int s && currentEnd is int e)
            return s >= e;

        var currentStart = ParseMinutes(current.StartTime);
        if (start is int s2 && currentStart is int cs)
            return s2 > cs;

        return false;
    }

    private static bool HasEnded(ModeBlock block, TimeSpan now)
    {
        var end = ParseMinutes(block.EndTime);
        if (end is int e)
            return e <= (int)now.TotalMinutes;
        var start = ParseMinutes(block.StartTime);
        return start is int s && s < (int)now.TotalMinutes;
    }

    private static bool TryReadBlock(JsonElement el, out ModeBlock block)
    {
        block = default;
        if (!JsonUtil.IsObject(el)) return false;
        var title = JsonUtil.TryString(el, "title") ?? string.Empty;
        var start = JsonUtil.TryString(el, "startTime") ?? string.Empty;
        var end = JsonUtil.TryString(el, "endTime") ?? string.Empty;
        var id = JsonUtil.TryString(el, "id") ?? string.Empty;
        var entry = JsonUtil.TryString(el, "entryAction") ?? string.Empty;
        var skipped = JsonUtil.TryBool(el, "skipped", out var s) && s;
        if (string.IsNullOrWhiteSpace(title)
            && string.IsNullOrWhiteSpace(start)
            && string.IsNullOrWhiteSpace(end)
            && string.IsNullOrWhiteSpace(id)
            && string.IsNullOrWhiteSpace(entry))
            return false;
        block = new ModeBlock(id, title.Trim(), start, end, entry.Trim(), skipped);
        return true;
    }

    private static int? ParseMinutes(string? value)
    {
        var normalized = TodayScheduleParser.NormalizeTime(value);
        if (TimeSpan.TryParse(normalized, CultureInfo.InvariantCulture, out var span))
            return (int)span.TotalMinutes;
        return null;
    }
}

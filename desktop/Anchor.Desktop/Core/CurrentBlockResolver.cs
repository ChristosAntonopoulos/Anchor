using System.Globalization;
using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// Resolves the active schedule block for desktop current_mode and today_schedule.
/// Prefers GET /api/today currentBlock when it is a real block. When that field is
/// missing or empty, picks the GET /api/schedule block whose [start, end) contains
/// local Now. Titles and times come only from the payloads.
/// </summary>
internal static class CurrentBlockResolver
{
    public static CurrentModeParser.ModeBlock? Resolve(
        JsonElement? today,
        JsonElement? schedule,
        DateTimeOffset now)
    {
        var fromToday = CurrentModeParser.ParseCurrent(today);
        if (fromToday is not null) return fromToday;
        return FindContaining(schedule, now.TimeOfDay);
    }

    public static TodayScheduleParser.Block? ResolveScheduleBlock(
        JsonElement? today,
        JsonElement? schedule,
        DateTimeOffset now)
    {
        var mode = Resolve(today, schedule, now);
        if (mode is not { } block) return null;
        return new TodayScheduleParser.Block(
            block.Id,
            string.IsNullOrWhiteSpace(block.Title) ? "Untitled" : block.Title,
            block.StartTime,
            block.EndTime,
            block.Skipped,
            Array.Empty<TodayScheduleParser.ChecklistItem>());
    }

    internal static CurrentModeParser.ModeBlock? FindContaining(JsonElement? schedule, TimeSpan localTime)
    {
        CurrentModeParser.ModeBlock? best = null;
        var bestStart = int.MaxValue;
        foreach (var block in CurrentModeParser.ParseSchedule(schedule))
        {
            if (!ContainsLocalTime(block.StartTime, block.EndTime, localTime)) continue;
            var start = ParseMinutes(block.StartTime);
            if (start is not int s) continue;
            if (best is null || s < bestStart)
            {
                best = block;
                bestStart = s;
            }
        }

        return best;
    }

    internal static bool ContainsLocalTime(string? startTime, string? endTime, TimeSpan localTime)
    {
        var start = ParseMinutes(startTime);
        var end = ParseMinutes(endTime);
        if (start is not int s || end is not int e) return false;
        var minutes = (int)localTime.TotalMinutes;
        return s <= minutes && minutes < e;
    }

    private static int? ParseMinutes(string? value)
    {
        var normalized = TodayScheduleParser.NormalizeTime(value);
        if (TimeSpan.TryParse(normalized, CultureInfo.InvariantCulture, out var span))
            return (int)span.TotalMinutes;
        return null;
    }
}

using System.Globalization;
using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// UI-free morning/evening tray-balloon rules. Prefer today's schedule routine
/// blocks; fall back to assistant morning/night only when no routine blocks
/// exist. Never invent a time. Safe mode never schedules. One balloon per
/// routine per local calendar day.
/// </summary>
internal static class RoutineReminderPolicy
{
    public const string SchedulePath = "schedule";
    public const string RoutinesPath = "assistant/routines";
    public const int BalloonTimeoutMs = 8_000;
    public const int RefreshIntervalMs = 60_000;

    /// <summary>Balloons stay tray-only: never TopMost, never steal focus, never open a cover.</summary>
    public const bool AllowTopmost = false;
    public const bool AllowFocusSteal = false;
    public const bool OpenCoverOnClick = false;
    public const bool AllowBlockingDialog = false;

    public readonly record struct Reminder(string Key, string Title, string StartTime, TimeSpan Start);

    public static bool IsSafeMode(bool safeCli, bool shiftHeldAtStart)
        => safeCli || shiftHeldAtStart;

    /// <summary>
    /// Safe-mode (Shift or --safe) must not schedule or show reminders.
    /// --no-home is tray-only for the home layer and still allows balloons.
    /// </summary>
    public static bool MaySchedule(bool safeCli, bool shiftHeldAtStart)
        => !IsSafeMode(safeCli, shiftHeldAtStart);

    /// <summary>
    /// Resolve reminder list from API snapshots.
    /// scheduleOk/routinesOk false means unreachable — do not guess.
    /// Fallback runs only when schedule succeeded and has no routine blocks.
    /// </summary>
    public static IReadOnlyList<Reminder> Resolve(
        JsonElement? schedule,
        bool scheduleOk,
        JsonElement? routines,
        bool routinesOk)
    {
        if (!scheduleOk) return Array.Empty<Reminder>();

        // Fallback only when today's schedule has no routine blocks at all.
        // Blocks without a startTime still count — do not invent a time or swap sources.
        if (CountScheduleRoutineBlocks(schedule) > 0)
            return ParseScheduleRoutines(schedule);

        if (!routinesOk) return Array.Empty<Reminder>();
        return ParseAssistantRoutines(routines);
    }

    /// <summary>Today's blocks with isRoutine true and skipped false, including those with no startTime.</summary>
    public static int CountScheduleRoutineBlocks(JsonElement? data)
    {
        var array = ReadArray(data);
        if (array == null) return 0;
        var count = 0;
        foreach (var el in JsonUtil.EnumerateArraySafe(array.Value))
        {
            if (!JsonUtil.IsObject(el)) continue;
            if (!(JsonUtil.TryBool(el, "isRoutine", out var isRoutine) && isRoutine)) continue;
            if (JsonUtil.TryBool(el, "skipped", out var skipped) && skipped) continue;
            count++;
        }

        return count;
    }

    public static IReadOnlyList<Reminder> ParseScheduleRoutines(JsonElement? data)
    {
        var array = ReadArray(data);
        if (array == null) return Array.Empty<Reminder>();

        var list = new List<Reminder>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var el in JsonUtil.EnumerateArraySafe(array.Value))
        {
            if (!TryReadScheduleReminder(el, out var reminder)) continue;
            if (!seen.Add(reminder.Key)) continue;
            list.Add(reminder);
        }

        return list
            .OrderBy(r => r.Start)
            .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<Reminder> ParseAssistantRoutines(JsonElement? data)
    {
        var array = ReadArray(data);
        if (array == null) return Array.Empty<Reminder>();

        var list = new List<Reminder>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var el in JsonUtil.EnumerateArraySafe(array.Value))
        {
            if (!TryReadAssistantReminder(el, out var reminder)) continue;
            if (!seen.Add(reminder.Key)) continue;
            list.Add(reminder);
        }

        return list
            .OrderBy(r => r.Start)
            .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static bool HasReachedStart(DateTime localNow, TimeSpan start)
        => localNow.TimeOfDay >= start;

    public static string LocalDateKey(DateTime localNow)
        => localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string DedupeId(string reminderKey, DateTime localNow)
        => $"{LocalDateKey(localNow)}|{reminderKey}";

    /// <summary>
    /// Reminders whose local start has been reached, not yet shown today.
    /// Safe mode or missing API data yields none.
    /// </summary>
    public static IReadOnlyList<Reminder> Due(
        IReadOnlyList<Reminder>? reminders,
        DateTime localNow,
        IReadOnlySet<string>? shownToday,
        bool safeCli,
        bool shiftHeldAtStart,
        bool dataAvailable)
    {
        if (!MaySchedule(safeCli, shiftHeldAtStart)) return Array.Empty<Reminder>();
        if (!dataAvailable) return Array.Empty<Reminder>();
        if (reminders == null || reminders.Count == 0) return Array.Empty<Reminder>();

        var shown = shownToday ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var due = new List<Reminder>();
        foreach (var reminder in reminders)
        {
            if (string.IsNullOrWhiteSpace(reminder.Key)) continue;
            if (!HasReachedStart(localNow, reminder.Start)) continue;
            if (shown.Contains(reminder.Key)) continue;
            due.Add(reminder);
        }

        return due;
    }

    public static HashSet<string> LoadShownKeys(string? json, DateTime localNow)
    {
        var empty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return empty;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!JsonUtil.IsObject(root)) return empty;
            var date = JsonUtil.TryString(root, "localDate");
            if (!string.Equals(date, LocalDateKey(localNow), StringComparison.Ordinal))
                return empty;
            if (!JsonUtil.TryArray(root, "shownKeys", out var keys)) return empty;
            foreach (var item in JsonUtil.EnumerateArraySafe(keys))
            {
                if (item.ValueKind != JsonValueKind.String) continue;
                string? value;
                try { value = item.GetString(); }
                catch (InvalidOperationException) { continue; }
                if (!string.IsNullOrWhiteSpace(value))
                    empty.Add(value.Trim());
            }
        }
        catch (JsonException)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        return empty;
    }

    public static string SerializeShownKeys(DateTime localNow, IEnumerable<string> shownKeys)
    {
        var keys = shownKeys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return JsonSerializer.Serialize(new
        {
            localDate = LocalDateKey(localNow),
            shownKeys = keys
        });
    }

    public static string BalloonTitle(Reminder reminder)
        => string.IsNullOrWhiteSpace(reminder.Title) ? "Routine" : reminder.Title.Trim();

    public static string BalloonText(Reminder reminder)
        => $"{reminder.StartTime} — {BalloonTitle(reminder)}";

    private static JsonElement? ReadArray(JsonElement? data)
    {
        if (data == null) return null;
        var root = data.Value;
        if (JsonUtil.IsArray(root)) return root;
        if (!JsonUtil.IsObject(root)) return null;
        if (JsonUtil.TryArray(root, "items", out var items)) return items;
        if (JsonUtil.TryArray(root, "blocks", out var blocks)) return blocks;
        if (JsonUtil.TryArray(root, "routines", out var routines)) return routines;
        return null;
    }

    private static bool TryReadScheduleReminder(JsonElement el, out Reminder reminder)
    {
        reminder = default;
        if (!JsonUtil.IsObject(el)) return false;
        if (!(JsonUtil.TryBool(el, "isRoutine", out var isRoutine) && isRoutine)) return false;
        if (JsonUtil.TryBool(el, "skipped", out var skipped) && skipped) return false;

        var title = JsonUtil.TryString(el, "title") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title)) return false;

        var startRaw = JsonUtil.TryString(el, "startTime");
        if (!TryParseStart(startRaw, out var start, out var startTime)) return false;

        var id = JsonUtil.TryString(el, "id");
        var key = !string.IsNullOrWhiteSpace(id)
            ? $"schedule:{id.Trim()}"
            : $"schedule:{title.Trim()}|{startTime}";
        reminder = new Reminder(key, title.Trim(), startTime, start);
        return true;
    }

    private static bool TryReadAssistantReminder(JsonElement el, out Reminder reminder)
    {
        reminder = default;
        if (!JsonUtil.IsObject(el)) return false;

        var keyName = JsonUtil.TryString(el, "key") ?? string.Empty;
        if (!IsMorningOrNight(keyName)) return false;

        var title = JsonUtil.TryString(el, "title") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title)) return false;

        if (!TryResolveAssistantStart(el, out var start, out var startTime)) return false;

        reminder = new Reminder(
            $"routine:{keyName.Trim().ToLowerInvariant()}",
            title.Trim(),
            startTime,
            start);
        return true;
    }

    private static bool IsMorningOrNight(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        return key.Equals("morning", StringComparison.OrdinalIgnoreCase)
            || key.Equals("night", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Prefer startTime. Else use triggerHour and triggerMinute only when both
    /// fields are present. Never invent 00:00 or catalog defaults.
    /// </summary>
    private static bool TryResolveAssistantStart(JsonElement el, out TimeSpan start, out string startTime)
    {
        start = default;
        startTime = string.Empty;

        var raw = JsonUtil.TryString(el, "startTime");
        if (TryParseStart(raw, out start, out startTime)) return true;

        if (!JsonUtil.TryInt(el, "triggerHour", out var hour)) return false;
        if (!JsonUtil.TryInt(el, "triggerMinute", out var minute)) return false;
        if (hour is < 0 or > 23 || minute is < 0 or > 59) return false;

        start = new TimeSpan(hour, minute, 0);
        startTime = start.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        return true;
    }

    internal static bool TryParseStart(string? value, out TimeSpan start, out string normalized)
    {
        start = default;
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = value.Trim();
        if (!TimeSpan.TryParse(trimmed, CultureInfo.InvariantCulture, out var span)
            && !(trimmed.Length >= 5
                && TimeSpan.TryParse(trimmed[..5], CultureInfo.InvariantCulture, out span)))
            return false;
        if (span < TimeSpan.Zero || span >= TimeSpan.FromDays(1)) return false;
        start = new TimeSpan(span.Hours, span.Minutes, 0);
        normalized = start.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        return true;
    }
}

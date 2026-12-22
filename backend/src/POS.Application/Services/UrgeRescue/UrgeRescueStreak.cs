using System.Globalization;

namespace POS.Application.Services.UrgeRescue;

/// <summary>
/// Consecutive local calendar days with at least one Urge Rescue win.
/// If today has no win yet, the streak still counts through yesterday.
/// </summary>
public static class UrgeRescueStreak
{
    public static bool TryNormalizeLocalDate(string? value, out string localDate)
    {
        localDate = string.Empty;
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (!DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return false;
        localDate = parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return true;
    }

    public static string UtcToday() => DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static int Compute(IEnumerable<string> localDates, string today)
    {
        if (!TryNormalizeLocalDate(today, out var todayKey))
            todayKey = UtcToday();

        var days = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in localDates)
        {
            if (TryNormalizeLocalDate(raw, out var key))
                days.Add(key);
        }

        if (days.Count == 0) return 0;

        var cursor = DateOnly.ParseExact(todayKey, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (!days.Contains(todayKey))
            cursor = cursor.AddDays(-1);

        var streak = 0;
        while (days.Contains(cursor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }
}

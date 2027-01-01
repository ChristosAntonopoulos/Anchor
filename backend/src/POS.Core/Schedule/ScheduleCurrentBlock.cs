namespace POS.Core.Schedule;

/// <summary>
/// Picks the active schedule block using the user's local clock.
/// Block start/end are wall-clock HH:mm values, not UTC.
/// </summary>
public static class ScheduleCurrentBlock
{
    /// <summary>
    /// Local time-of-day for <paramref name="utcNow"/> in <paramref name="timeZone"/>.
    /// </summary>
    public static TimeSpan LocalTimeOfDay(DateTime utcNow, TimeZoneInfo timeZone)
    {
        var utc = utcNow.Kind == DateTimeKind.Utc
            ? utcNow
            : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone).TimeOfDay;
    }

    /// <summary>
    /// True when <paramref name="localTime"/> is in [start, end).
    /// Invalid times are not active.
    /// </summary>
    public static bool ContainsLocalTime(string? startTime, string? endTime, TimeSpan localTime)
    {
        if (!TimeSpan.TryParse(startTime, out var start) || !TimeSpan.TryParse(endTime, out var end))
            return false;
        return start <= localTime && end > localTime;
    }
}

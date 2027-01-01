using System.Globalization;

namespace POS.Application.Services.Money;

/// <summary>
/// Calendar days for money in Europe/Athens.
/// </summary>
public static class MoneyDates
{
    public static TimeZoneInfo AthensTimeZone { get; } = ResolveAthens();

    public static DateTime AthensToday() =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, AthensTimeZone).Date;

    public static string AthensTodayString() => AthensToday().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string CurrentMonth() => AthensToday().ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public static DateTime ToAthensLocalDate(DateTime instant)
    {
        var utc = instant.Kind switch
        {
            DateTimeKind.Utc => instant,
            DateTimeKind.Local => instant.ToUniversalTime(),
            _ => DateTime.SpecifyKind(instant, DateTimeKind.Utc)
        };
        return TimeZoneInfo.ConvertTimeFromUtc(utc, AthensTimeZone).Date;
    }

    public static string ToAthensDayString(DateTime instant) =>
        ToAthensLocalDate(instant).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static DateTime ParseDay(string date) =>
        DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None);

    public static (DateTime Start, DateTime End) MonthRange(string month)
    {
        var start = DateTime.ParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None);
        return (start, start.AddMonths(1).AddDays(-1));
    }

    public static string PreviousMonth(string month)
    {
        var start = DateTime.ParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None);
        return start.AddMonths(-1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }

    public static string NextMonth(string month)
    {
        var start = DateTime.ParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None);
        return start.AddMonths(1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
    }

    public static bool TryParseSourceTimestamp(string? sourceNotificationId, out DateTime utc)
    {
        utc = default;
        if (string.IsNullOrWhiteSpace(sourceNotificationId))
        {
            return false;
        }

        var lastColon = sourceNotificationId.LastIndexOf(':');
        if (lastColon < 0 || lastColon == sourceNotificationId.Length - 1)
        {
            return false;
        }

        if (!long.TryParse(sourceNotificationId[(lastColon + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var ms)
            || ms <= 0)
        {
            return false;
        }

        try
        {
            utc = DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime;
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    public static bool IsMonth(string? month) =>
        !string.IsNullOrWhiteSpace(month)
        && DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    public static bool IsDay(string? date) =>
        !string.IsNullOrWhiteSpace(date)
        && DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static TimeZoneInfo ResolveAthens()
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Athens", out var iana))
        {
            return iana;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("GTB Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}

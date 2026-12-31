using System.Globalization;
using POS.Core.Exceptions;

namespace POS.Application.Services.Steps;

/// <summary>
/// Validation, goal clamp, source ranking, and calendar helpers for daily steps.
/// </summary>
public static class StepsRules
{
    public const int DefaultDailyGoal = 8000;
    public const int MinDailyGoal = 1000;
    public const int MaxDailyGoal = 100_000;
    public const int MaxStepsPerDay = 200_000;
    public const int MaxRangeDays = 90;

    public const string SourceHealthConnect = "health_connect";
    public const string SourceStepCounter = "step_counter";
    public const string SourceManual = "manual";

    public static string NormalizeDate(string? date)
    {
        var value = (date ?? string.Empty).Trim();
        if (!DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ValidationException("date", "Date must be YYYY-MM-DD.");
        return value;
    }

    public static int NormalizeSteps(int steps)
    {
        if (steps < 0)
            throw new ValidationException("steps", "Steps cannot be negative.");
        if (steps > MaxStepsPerDay)
            throw new ValidationException("steps", $"Steps cannot exceed {MaxStepsPerDay}.");
        return steps;
    }

    public static string NormalizeSource(string? source)
    {
        var value = (source ?? string.Empty).Trim().ToLowerInvariant();
        if (value is SourceHealthConnect or SourceStepCounter or SourceManual)
            return value;
        throw new ValidationException("source", "Source must be health_connect, step_counter, or manual.");
    }

    public static int ClampDailyGoal(int? goal)
    {
        var value = goal ?? DefaultDailyGoal;
        if (value < MinDailyGoal) return MinDailyGoal;
        if (value > MaxDailyGoal) return MaxDailyGoal;
        return value;
    }

    /// <summary>
    /// Health Connect is the preferred source. A later step-counter report must not overwrite it.
    /// </summary>
    public static bool IncomingWins(string? existingSource, string incomingSource)
    {
        if (string.IsNullOrWhiteSpace(existingSource))
            return true;
        if (existingSource == SourceHealthConnect && incomingSource == SourceStepCounter)
            return false;
        return true;
    }

    public static (string From, string To) NormalizeRange(string? from, string? to, DateTime todayLocal)
    {
        var today = todayLocal.Date;
        var toDate = string.IsNullOrWhiteSpace(to)
            ? today
            : DateTime.ParseExact(NormalizeDate(to), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var fromDate = string.IsNullOrWhiteSpace(from)
            ? toDate.AddDays(-29)
            : DateTime.ParseExact(NormalizeDate(from), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (fromDate > toDate)
            throw new ValidationException("from", "from must be on or before to.");
        if ((toDate - fromDate).TotalDays > MaxRangeDays - 1)
            throw new ValidationException("from", $"Range cannot exceed {MaxRangeDays} days.");
        return (fromDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), toDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    public static IReadOnlyList<string> DatesInclusive(string from, string to)
    {
        var start = DateTime.ParseExact(from, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var end = DateTime.ParseExact(to, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var dates = new List<string>();
        for (var day = start; day <= end; day = day.AddDays(1))
            dates.Add(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return dates;
    }
}

using System.Globalization;
using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// Parse of GET /api/steps/today. Steps and dailyGoal come only from the payload.
/// A missing dailyGoal is left unset; a missing steps value is not invented.
/// </summary>
internal static class TodayStepsParser
{
    public readonly record struct Snapshot(int Steps, int? DailyGoal);

    public static Snapshot? Parse(JsonElement? data)
    {
        if (data == null) return null;
        var root = Unwrap(data.Value);
        if (!JsonUtil.IsObject(root)) return null;
        if (!JsonUtil.TryInt(root, "steps", out var steps)) return null;

        int? dailyGoal = null;
        if (JsonUtil.TryInt(root, "dailyGoal", out var goal))
            dailyGoal = goal;

        return new Snapshot(steps, dailyGoal);
    }

    public static string Format(Snapshot snapshot)
    {
        var steps = snapshot.Steps.ToString(CultureInfo.InvariantCulture);
        if (snapshot.DailyGoal is not int goal)
            return steps;
        return $"{steps} / {goal.ToString(CultureInfo.InvariantCulture)}";
    }

    private static JsonElement Unwrap(JsonElement data)
    {
        if (JsonUtil.IsObject(data) && JsonUtil.TryObject(data, "data", out var inner)
            && JsonUtil.TryInt(inner, "steps", out _))
            return inner;
        return data;
    }
}

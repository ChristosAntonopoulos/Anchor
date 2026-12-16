namespace POS.Application.Services.PhoneLock;

/// <summary>Pure helpers shared with tests (mirrors service calendar math).</summary>
public static class PhoneLockPolicy
{
    public static bool InWindow(int nowMinutes, int start, int end)
        => PhoneLockService.InWindow(nowMinutes, start, end);

    public static string CapLocalDate(DateTime localNow, string resetTime)
        => PhoneLockService.CapLocalDate(localNow, resetTime);

    public static int ParseHhMm(string? value, int fallback)
        => PhoneLockService.ParseHhMm(value, fallback);
}

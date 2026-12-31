namespace Anchor.Desktop;

/// <summary>
/// UI-free hang policy. Recovery may hide and exit only this process.
/// Sleep/resume gaps are treated as suspend, not a hang.
/// </summary>
internal static class HangWatchdogPolicy
{
    /// <summary>UI heartbeat older than this is a hang. Longer than a 1s timer miss.</summary>
    public const int HangTimeoutMs = 20_000;

    /// <summary>Background watchdog loop interval.</summary>
    public const int CheckIntervalMs = 2_000;

    /// <summary>
    /// Watchdog loop delayed more than this means the process was suspended
    /// (sleep/hibernate). Reset the heartbeat; do not recover.
    /// </summary>
    public const int SuspendGapMs = 8_000;

    public static bool IsHung(long lastBeatUtcTicks, long nowUtcTicks, int timeoutMs = HangTimeoutMs)
    {
        if (lastBeatUtcTicks <= 0 || nowUtcTicks <= 0 || timeoutMs <= 0)
            return false;
        if (nowUtcTicks < lastBeatUtcTicks)
            return false;
        var elapsedMs = (nowUtcTicks - lastBeatUtcTicks) / TimeSpan.TicksPerMillisecond;
        return elapsedMs >= timeoutMs;
    }

    public static bool IsWatchdogLoopDelayed(
        long lastLoopUtcTicks,
        long nowUtcTicks,
        int suspendGapMs = SuspendGapMs)
    {
        if (lastLoopUtcTicks <= 0 || nowUtcTicks <= 0 || suspendGapMs <= 0)
            return false;
        if (nowUtcTicks < lastLoopUtcTicks)
            return false;
        var elapsedMs = (nowUtcTicks - lastLoopUtcTicks) / TimeSpan.TicksPerMillisecond;
        return elapsedMs >= suspendGapMs;
    }

    /// <summary>
    /// Recover only when the UI heartbeat is stale and the watchdog itself was not paused.
    /// </summary>
    public static bool ShouldRecover(
        long lastBeatUtcTicks,
        long lastLoopUtcTicks,
        long nowUtcTicks)
    {
        if (IsWatchdogLoopDelayed(lastLoopUtcTicks, nowUtcTicks))
            return false;
        return IsHung(lastBeatUtcTicks, nowUtcTicks);
    }

    /// <summary>Hang recovery may only act on this process. Never a user process.</summary>
    public static bool MayActOnProcess(int targetPid, int selfPid)
        => selfPid > 0 && targetPid == selfPid;
}

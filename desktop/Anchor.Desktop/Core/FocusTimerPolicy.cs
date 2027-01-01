using System.Globalization;
using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// UI-free local focus-timer rules. Duration comes only from
/// GET /api/phone-lock/config focusSession.defaultMinutes. Never invent a
/// duration. Never start a phone-lock focus session or lock. Safe mode never
/// offers or starts the timer.
/// </summary>
internal static class FocusTimerPolicy
{
    public const string ConfigPath = "phone-lock/config";
    public const string StartMenuText = "Start focus timer";
    public const string StopMenuText = "Stop focus timer";
    public const string WindowTitle = "Focus timer";
    public const string CloseButtonText = "Close/Stop";
    public const string BalloonTitle = "Focus timer";
    public const string BalloonText = "Focus time is up.";
    public const string UnreachableNote = "Can't reach Anchor";
    public const string MissingDurationNote = "No focus duration in phone-lock config";
    public const int BalloonTimeoutMs = 8_000;
    public const int TrayTextMax = 63;

    /// <summary>Timer stays a small normal window: never TopMost, fullscreen, overlay, or input block.</summary>
    public const bool AllowTopmost = false;
    public const bool AllowFullscreen = false;
    public const bool AllowOverlay = false;
    public const bool AllowFocusSteal = false;
    public const bool AllowInputBlock = false;
    public const bool AllowKeyboardHook = false;
    public const bool AllowMouseHook = false;
    public const bool AllowLock = false;
    public const bool AllowBlockingDialog = false;
    public const bool CallFocusStart = false;
    public const bool CallFocusEnd = false;
    public const bool CallFocusFail = false;
    public const bool CreateLock = false;
    public const bool ClearLock = false;

    public static bool IsSafeMode(bool safeCli, bool shiftHeldAtStart)
        => safeCli || shiftHeldAtStart;

    /// <summary>
    /// Safe-mode (Shift or --safe) must not offer or start the focus timer.
    /// --no-home is tray-only for the home layer and still allows the timer.
    /// </summary>
    public static bool MayOffer(bool safeCli, bool shiftHeldAtStart)
        => !IsSafeMode(safeCli, shiftHeldAtStart);

    public static bool MayStart(bool safeCli, bool shiftHeldAtStart)
        => MayOffer(safeCli, shiftHeldAtStart);

    /// <summary>
    /// Read a positive defaultMinutes from a successful config snapshot.
    /// Unreachable config, missing focusSession, or non-positive minutes fail.
    /// Never invent 25/30 or any other duration.
    /// </summary>
    public static bool TryReadDefaultMinutes(JsonElement? config, bool configOk, out int minutes)
    {
        minutes = 0;
        if (!configOk || config == null) return false;
        if (!JsonUtil.IsObject(config.Value)) return false;
        if (!JsonUtil.TryObject(config.Value, "focusSession", out var session)) return false;
        if (!JsonUtil.TryInt(session, "defaultMinutes", out var value)) return false;
        if (value <= 0) return false;
        minutes = value;
        return true;
    }

    /// <summary>Minutes to seconds. Overflow or non-positive minutes fail; do not invent.</summary>
    public static bool TryDurationSeconds(int minutes, out int seconds)
    {
        seconds = 0;
        if (minutes <= 0) return false;
        if (minutes > int.MaxValue / 60) return false;
        seconds = minutes * 60;
        return seconds > 0;
    }

    public static bool TryStartSeconds(JsonElement? config, bool configOk, out int seconds)
    {
        seconds = 0;
        if (!TryReadDefaultMinutes(config, configOk, out var minutes)) return false;
        return TryDurationSeconds(minutes, out seconds);
    }

    public static int TickRemaining(int remainingSeconds)
        => remainingSeconds > 0 ? remainingSeconds - 1 : 0;

    public static bool IsComplete(int remainingSeconds) => remainingSeconds <= 0;

    public static string FormatRemaining(int remainingSeconds)
    {
        if (remainingSeconds < 0) remainingSeconds = 0;
        var hours = remainingSeconds / 3600;
        var minutes = (remainingSeconds % 3600) / 60;
        var seconds = remainingSeconds % 60;
        if (hours > 0)
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", hours, minutes, seconds);
        return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", minutes, seconds);
    }

    public static string WindowRemainingText(int remainingSeconds)
        => FormatRemaining(remainingSeconds);

    public static string TrayText(string summary, int remainingSeconds, bool running)
    {
        var baseText = string.IsNullOrWhiteSpace(summary) ? "Anchor Desktop" : summary.Trim();
        if (!running) return TruncateTray(baseText);
        var combined = $"Focus {FormatRemaining(remainingSeconds)} · {baseText}";
        return TruncateTray(combined);
    }

    public static string TruncateTray(string text)
    {
        if (string.IsNullOrEmpty(text)) return "Anchor Desktop";
        return text.Length <= TrayTextMax ? text : text[..TrayTextMax];
    }

    public static bool IsDismissKey(string? key) =>
        string.Equals(key, "Escape", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "Esc", StringComparison.OrdinalIgnoreCase);

    /// <summary>Esc, Alt+F4, or the Close/Stop control ends the countdown immediately.</summary>
    public static bool IsDismissRequest(string? key, bool altF4, bool closeControl)
        => closeControl || altF4 || IsDismissKey(key);

    public static bool ShouldShowCompleteBalloon(bool completedNaturally, bool alreadyShown)
        => completedNaturally && !alreadyShown;

    /// <summary>
    /// A failed start stays a tray balloon. Never invent a duration and never
    /// open a blocking dialog, overlay, or lock.
    /// </summary>
    public static string StartFailureText(bool configOk)
        => configOk ? MissingDurationNote : UnreachableNote;

    public static bool ShouldShowStartFailedBalloon(bool startFailed, bool cancelledOrDisposed)
        => startFailed && !cancelledOrDisposed;
}

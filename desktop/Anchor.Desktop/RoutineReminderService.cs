using System.Text.Json;
using Anchor.Desktop.Core;

namespace Anchor.Desktop;

/// <summary>
/// Tray-only routine reminders. Polls existing schedule/routines APIs, shows
/// one NotifyIcon balloon per routine per local day, and persists shown keys
/// so a restart does not repeat. Safe mode never starts this service.
/// </summary>
internal sealed class RoutineReminderService : IDisposable
{
    private readonly ApiClient _api;
    private readonly NotifyIcon _tray;
    private readonly bool _enabled;
    private readonly string _storePath;
    private readonly object _gate = new();

    private IReadOnlyList<RoutineReminderPolicy.Reminder> _reminders = Array.Empty<RoutineReminderPolicy.Reminder>();
    private HashSet<string> _shownToday = new(StringComparer.OrdinalIgnoreCase);
    private string _shownDate = "";
    private bool _dataAvailable;
    private bool _refreshInFlight;
    private DateTime _lastRefreshUtc = DateTime.MinValue;
    private bool _disposed;

    public RoutineReminderService(ApiClient api, NotifyIcon tray, bool safeCli, bool shiftHeldAtStart)
    {
        _api = api;
        _tray = tray;
        _enabled = RoutineReminderPolicy.MaySchedule(safeCli, shiftHeldAtStart);
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AnchorDesktop");
        Directory.CreateDirectory(dir);
        _storePath = Path.Combine(dir, "routine-reminders.json");
        if (_enabled)
            LoadShown(DateTime.Now);
    }

    public bool Enabled => _enabled;

    public void Tick(DateTime localNow)
    {
        if (!_enabled || _disposed) return;

        try { MaybeRefresh(localNow); }
        catch (Exception ex) { AppLog.Error("RoutineReminder refresh", ex); }

        try { ShowDue(localNow); }
        catch (Exception ex) { AppLog.Error("RoutineReminder show", ex); }
    }

    private void MaybeRefresh(DateTime localNow)
    {
        EnsureShownDate(localNow);
        if (_refreshInFlight) return;
        if (_lastRefreshUtc != DateTime.MinValue
            && (DateTime.UtcNow - _lastRefreshUtc).TotalMilliseconds < RoutineReminderPolicy.RefreshIntervalMs)
            return;

        _refreshInFlight = true;
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        try
        {
            var schedule = await _api.GetAsync(RoutineReminderPolicy.SchedulePath).ConfigureAwait(true);
            var scheduleOk = schedule != null;
            JsonElement? routines = null;
            var routinesOk = false;

            if (scheduleOk && RoutineReminderPolicy.CountScheduleRoutineBlocks(schedule) == 0)
            {
                routines = await _api.GetAsync(RoutineReminderPolicy.RoutinesPath).ConfigureAwait(true);
                routinesOk = routines != null;
            }

            var resolved = RoutineReminderPolicy.Resolve(schedule, scheduleOk, routines, routinesOk);
            var scheduleHasRoutines = scheduleOk && RoutineReminderPolicy.CountScheduleRoutineBlocks(schedule) > 0;
            lock (_gate)
            {
                if (scheduleHasRoutines || (scheduleOk && routinesOk))
                {
                    _reminders = resolved;
                    _dataAvailable = true;
                }
                else
                {
                    // Unreachable or incomplete fallback — skip this cycle; do not guess.
                    _reminders = Array.Empty<RoutineReminderPolicy.Reminder>();
                    _dataAvailable = false;
                }

                _lastRefreshUtc = DateTime.UtcNow;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("RoutineReminder RefreshAsync", ex);
            lock (_gate)
            {
                _reminders = Array.Empty<RoutineReminderPolicy.Reminder>();
                _dataAvailable = false;
                _lastRefreshUtc = DateTime.UtcNow;
            }
        }
        finally
        {
            _refreshInFlight = false;
        }
    }

    private void ShowDue(DateTime localNow)
    {
        EnsureShownDate(localNow);

        IReadOnlyList<RoutineReminderPolicy.Reminder> due;
        lock (_gate)
        {
            due = RoutineReminderPolicy.Due(
                _reminders,
                localNow,
                _shownToday,
                safeCli: false,
                shiftHeldAtStart: false,
                _dataAvailable);
        }

        if (due.Count == 0) return;

        // One balloon per tick so Windows does not replace an unread reminder.
        var next = due[0];
        ShowBalloon(next);
        MarkShown(next.Key, localNow);
    }

    private void ShowBalloon(RoutineReminderPolicy.Reminder reminder)
    {
        try
        {
            _tray.ShowBalloonTip(
                RoutineReminderPolicy.BalloonTimeoutMs,
                RoutineReminderPolicy.BalloonTitle(reminder),
                RoutineReminderPolicy.BalloonText(reminder),
                ToolTipIcon.Info);
            AppLog.Info($"Routine reminder balloon: {reminder.Key} {reminder.StartTime}");
        }
        catch (Exception ex)
        {
            AppLog.Error("RoutineReminder ShowBalloonTip", ex);
        }
    }

    private void MarkShown(string key, DateTime localNow)
    {
        lock (_gate)
        {
            _shownToday.Add(key);
            PersistShownUnlocked(localNow);
        }
    }

    private void EnsureShownDate(DateTime localNow)
    {
        var date = RoutineReminderPolicy.LocalDateKey(localNow);
        lock (_gate)
        {
            if (string.Equals(_shownDate, date, StringComparison.Ordinal)) return;
            LoadShownUnlocked(localNow);
        }
    }

    private void LoadShown(DateTime localNow)
    {
        lock (_gate) LoadShownUnlocked(localNow);
    }

    private void LoadShownUnlocked(DateTime localNow)
    {
        _shownDate = RoutineReminderPolicy.LocalDateKey(localNow);
        try
        {
            var json = File.Exists(_storePath) ? File.ReadAllText(_storePath) : null;
            _shownToday = RoutineReminderPolicy.LoadShownKeys(json, localNow);
        }
        catch (Exception ex)
        {
            AppLog.Error("RoutineReminder load shown", ex);
            _shownToday = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void PersistShownUnlocked(DateTime localNow)
    {
        try
        {
            var json = RoutineReminderPolicy.SerializeShownKeys(localNow, _shownToday);
            File.WriteAllText(_storePath, json);
        }
        catch (Exception ex)
        {
            AppLog.Error("RoutineReminder persist shown", ex);
        }
    }

    public void Dispose()
    {
        _disposed = true;
    }
}

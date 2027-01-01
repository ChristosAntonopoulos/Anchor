using Anchor.Desktop.Core;
using Anchor.Desktop.Host;

namespace Anchor.Desktop;

/// <summary>
/// Local deep-work countdown. Duration is read only from
/// GET /api/phone-lock/config focusSession.defaultMinutes. Does not start,
/// end, or fail a phone-lock focus session, and does not create or clear a lock.
/// Safe mode never constructs this service.
/// </summary>
internal sealed class FocusTimerService : IDisposable
{
    private readonly ApiClient _api;
    private readonly NotifyIcon _tray;
    private readonly bool _enabled;
    private readonly object _gate = new();

    private FocusTimerWindow? _window;
    private bool _running;
    private bool _startInFlight;
    private bool _completeBalloonShown;
    private int _remainingSeconds;
    private int _startGeneration;
    private bool _disposed;

    public FocusTimerService(ApiClient api, NotifyIcon tray, bool safeCli, bool shiftHeldAtStart)
    {
        _api = api;
        _tray = tray;
        _enabled = FocusTimerPolicy.MayStart(safeCli, shiftHeldAtStart);
    }

    public bool Enabled => _enabled;
    public bool Running
    {
        get { lock (_gate) return _running; }
    }

    public int RemainingSeconds
    {
        get { lock (_gate) return _remainingSeconds; }
    }

    public void RequestStart()
    {
        if (!_enabled || _disposed) return;
        lock (_gate)
        {
            if (_running || _startInFlight) return;
            _startInFlight = true;
        }

        _ = StartAsync();
    }

    public void Stop()
    {
        EndCountdown(showWindowClose: true);
    }

    public void Tick()
    {
        if (!_enabled || _disposed) return;

        int remaining;
        bool complete;
        lock (_gate)
        {
            if (!_running) return;
            _remainingSeconds = FocusTimerPolicy.TickRemaining(_remainingSeconds);
            remaining = _remainingSeconds;
            complete = FocusTimerPolicy.IsComplete(_remainingSeconds);
        }

        if (complete)
            Complete();
        else
            UpdateUi(remaining);
    }

    public string FormatTrayText(string summary)
    {
        lock (_gate)
            return FocusTimerPolicy.TrayText(summary, _remainingSeconds, _running);
    }

    private async Task StartAsync()
    {
        try
        {
            if (!_enabled || _disposed) return;

            int generation;
            lock (_gate) generation = _startGeneration;

            var config = await _api.GetAsync(FocusTimerPolicy.ConfigPath).ConfigureAwait(true);
            var configOk = config != null;
            bool cancelled;
            lock (_gate) cancelled = _disposed || generation != _startGeneration;
            if (cancelled) return;

            if (!FocusTimerPolicy.TryStartSeconds(config, configOk, out var seconds))
            {
                AppLog.Info("Focus timer not started — no positive defaultMinutes from phone-lock/config");
                ShowStartFailedBalloon(FocusTimerPolicy.StartFailureText(configOk));
                return;
            }

            lock (_gate)
            {
                if (_disposed || generation != _startGeneration) return;
                _running = true;
                _completeBalloonShown = false;
                _remainingSeconds = seconds;
            }

            ShowWindow(seconds);
            AppLog.Info($"Focus timer started ({seconds}s from config defaultMinutes)");
        }
        catch (Exception ex)
        {
            AppLog.Error("FocusTimer StartAsync", ex);
            ShowStartFailedBalloon(FocusTimerPolicy.UnreachableNote);
        }
        finally
        {
            lock (_gate) _startInFlight = false;
        }
    }

    private void Complete()
    {
        bool showBalloon;
        lock (_gate)
        {
            if (!_running) return;
            _running = false;
            _remainingSeconds = 0;
            showBalloon = FocusTimerPolicy.ShouldShowCompleteBalloon(
                completedNaturally: true,
                alreadyShown: _completeBalloonShown);
            _completeBalloonShown = true;
        }

        CloseWindow();
        if (showBalloon)
            ShowCompleteBalloon();
    }

    private void EndCountdown(bool showWindowClose)
    {
        lock (_gate)
        {
            _running = false;
            _remainingSeconds = 0;
            _startGeneration++;
        }

        if (showWindowClose)
            CloseWindow();
    }

    private void ShowWindow(int remainingSeconds)
    {
        Dispatch(() =>
        {
            try
            {
                _window ??= CreateWindow();
                _window.Topmost = false;
                _window.ShowRemaining(remainingSeconds);
            }
            catch (Exception ex)
            {
                AppLog.Error("FocusTimer ShowWindow", ex);
            }
        });
    }

    private void UpdateUi(int remainingSeconds)
    {
        Dispatch(() =>
        {
            try { _window?.UpdateRemaining(remainingSeconds); }
            catch (Exception ex) { AppLog.Error("FocusTimer UpdateUi", ex); }
        });
    }

    private void CloseWindow()
    {
        Dispatch(() =>
        {
            try { _window?.DismissNow(); }
            catch (Exception ex) { AppLog.Error("FocusTimer CloseWindow", ex); }
        });
    }

    private FocusTimerWindow CreateWindow()
    {
        var window = new FocusTimerWindow();
        System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(window);
        window.StopRequested += () =>
        {
            // Early stop just ends the countdown. No lock, no focus/end.
            EndCountdown(showWindowClose: false);
        };
        return window;
    }

    private void ShowCompleteBalloon()
        => ShowBalloon(FocusTimerPolicy.BalloonText, "Focus timer complete balloon");

    private void ShowStartFailedBalloon(string text)
    {
        bool cancelled;
        lock (_gate) cancelled = _disposed;
        if (!FocusTimerPolicy.ShouldShowStartFailedBalloon(startFailed: true, cancelledOrDisposed: cancelled))
            return;
        ShowBalloon(text, "Focus timer start-failed balloon");
    }

    private void ShowBalloon(string text, string log)
    {
        try
        {
            _tray.ShowBalloonTip(
                FocusTimerPolicy.BalloonTimeoutMs,
                FocusTimerPolicy.BalloonTitle,
                text,
                ToolTipIcon.Info);
            AppLog.Info(log);
        }
        catch (Exception ex)
        {
            AppLog.Error("FocusTimer ShowBalloonTip", ex);
        }
    }

    private static void Dispatch(Action action)
    {
        try
        {
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher == null)
            {
                action();
                return;
            }

            if (dispatcher.CheckAccess())
                action();
            else
                dispatcher.Invoke(action);
        }
        catch (Exception ex)
        {
            AppLog.Error("FocusTimer Dispatch", ex);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        EndCountdown(showWindowClose: false);
        Dispatch(() =>
        {
            try { _window?.ForceClose(); }
            catch (Exception ex) { AppLog.Error("FocusTimer ForceClose", ex); }
            _window = null;
        });
    }
}

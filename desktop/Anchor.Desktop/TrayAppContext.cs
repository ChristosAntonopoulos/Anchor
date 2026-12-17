using System.Text.Json;
using Anchor.Desktop.Core;
using Anchor.Desktop.Host;

namespace Anchor.Desktop;

internal sealed class TrayAppContext : ApplicationContext
{
    private readonly AppConfig _config;
    private readonly ApiClient _api;
    private readonly UsageBuffer _usage = new();
    private readonly ForegroundTracker _foreground = new();
    private readonly OnTrackService _onTrack;
    private readonly NotifyIcon _tray;
    private readonly OverlayForm _overlay = new();
    private readonly System.Windows.Forms.Timer _secondTimer = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 15_000 };
    private readonly System.Windows.Forms.Timer _usageTimer = new() { Interval = 60_000 };

    private readonly DataHub _dataHub;
    private readonly LayoutService _layouts;
    private readonly WidgetRegistry _registry = new();
    private readonly MessageBus _bus = new();
    private ShellWindow? _shell;
    private int _startupDelaySec = 2;
    private int _layoutPollSec = 60;

    private HashSet<string> _allowlist = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _capLocked = new(StringComparer.OrdinalIgnoreCase);
    private bool _lockActive;
    private bool _focusActive;
    private string _lockReason = string.Empty;
    private int? _remainingSeconds;
    private string _traySummary = "Anchor Desktop";
    private DateTime _lastSampleUtc = DateTime.UtcNow;
    private string _scoreText = "—";
    private string _capsText = "—";
    private string _habitText = "—";
    private int _pollFailStreak;
    private bool _pollInFlight;
    private bool _statusOk;
    private bool _shellKiosk;
    private readonly System.Windows.Forms.Timer _pollRetryTimer = new() { Interval = 3_000 };

    public TrayAppContext()
    {
        _config = AppConfig.Load();
        _api = new ApiClient(_config);
        _onTrack = new OnTrackService(_api, _config);
        _dataHub = new DataHub(_api);
        _layouts = new LayoutService(_api);

        // Autostart only when config says true — never re-add Run key when false.
        if (_config.Autostart)
            Autostart.SetEnabled(true);
        else
            Autostart.SetEnabled(false);

        _overlay.UnlockWithCodeRequested += TryUnlockWithCodeAsync;
        _overlay.EmergencyPassRequested += TryEmergencyPassAsync;
        _overlay.FailsafeHideRequested += () =>
        {
            AppLog.Info("Overlay failsafe hide — clearing local lock display state");
            _statusOk = false;
        };

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Visible = true,
            Text = "Anchor Desktop"
        };
        _tray.ContextMenuStrip = BuildMenu();
        _tray.DoubleClick += (_, _) => ShowShell();

        _foreground.SyncContext = SynchronizationContext.Current;
        _foreground.Start();
        _foreground.Changed += () =>
        {
            try { EvaluateOverlay(); }
            catch (Exception ex) { AppLog.Error("Foreground.Changed", ex); }
        };

        _secondTimer.Tick += (_, _) =>
        {
            try { OnSecond(); }
            catch (Exception ex) { AppLog.Error("secondTimer", ex); }
        };
        _statusTimer.Tick += (_, _) => _ = SafePollStatusAsync("statusTimer");
        _usageTimer.Tick += async (_, _) =>
        {
            try { await FlushUsageAsync(); }
            catch (Exception ex) { AppLog.Error("usageTimer", ex); }
        };
        _pollRetryTimer.Tick += (_, _) =>
        {
            _pollRetryTimer.Stop();
            _ = SafePollStatusAsync("pollRetry");
        };

        _secondTimer.Start();
        _statusTimer.Start();
        _usageTimer.Start();

        _ = SafePollStatusAsync("initial");
        _ = StartShellWhenReadyAsync();
    }

    private async Task StartShellWhenReadyAsync()
    {
        try
        {
            var cfg = await _api.GetAsync("desktop/shell-config").ConfigureAwait(true);
            if (cfg is { } c && JsonUtil.IsObject(c))
            {
                if (JsonUtil.TryInt(c, "startupDelaySec", out var d))
                    _startupDelaySec = Math.Clamp(d, 0, 120);
                if (JsonUtil.TryInt(c, "layoutPollSec", out var p))
                    _layoutPollSec = Math.Clamp(p, 15, 600);
                // Fullscreen/kiosk ONLY when shell-config explicitly enables it.
                _shellKiosk = (JsonUtil.TryBool(c, "fullscreen", out var fs) && fs)
                    || (JsonUtil.TryBool(c, "kiosk", out var k) && k);
            }

            if (_startupDelaySec > 0)
                await Task.Delay(TimeSpan.FromSeconds(_startupDelaySec)).ConfigureAwait(true);

            ShowShell();
        }
        catch (Exception ex)
        {
            AppLog.Error("StartShellWhenReadyAsync", ex);
            // Config/API failure → normal window, never kiosk.
            _shellKiosk = false;
            try { ShowShell(); }
            catch (Exception ex2) { AppLog.Error("ShowShell fallback", ex2); }
        }
    }

    private void ShowShell()
    {
        void Open()
        {
            if (_shell == null)
            {
                _shell = new ShellWindow(_layouts, _registry, _dataHub, _bus);
                _shell.CloseToTrayRequested += () => AppLog.Info("Shell hidden to tray");
                System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(_shell);
                _ = BootstrapShellAsync(_shell);
            }

            // Default non-Topmost; kiosk only if shell-config explicitly enabled.
            _shell.ApplyShellConfig(_shellKiosk);
            _shell.Topmost = false;
            if (!_shell.IsVisible)
                _shell.Show();
            if (!_shellKiosk && _shell.WindowState == System.Windows.WindowState.Minimized)
                _shell.WindowState = System.Windows.WindowState.Normal;
            _shell.Activate();
            _shell.Resume();
        }

        try
        {
            if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == true)
                Open();
            else if (System.Windows.Application.Current != null)
                System.Windows.Application.Current.Dispatcher.Invoke(Open);
            else
                Open();
        }
        catch (Exception ex)
        {
            AppLog.Error("ShowShell", ex);
            try { _shell?.HideToTray(); } catch { /* stay in tray */ }
        }
    }

    private async Task BootstrapShellAsync(ShellWindow shell)
    {
        try
        {
            await shell.BootstrapAsync(_layoutPollSec).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Error("BootstrapShellAsync", ex);
            // Startup failure must not leave a blocking black window — fall back to tray.
            try
            {
                void Hide() => shell.HideToTray();
                if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == true)
                    Hide();
                else
                    System.Windows.Application.Current?.Dispatcher.Invoke(Hide);
            }
            catch (Exception hideEx)
            {
                AppLog.Error("BootstrapShellAsync hide-to-tray", hideEx);
            }
        }
    }

    private async Task SafePollStatusAsync(string reason)
    {
        if (_pollInFlight) return;
        _pollInFlight = true;
        try
        {
            await PollStatusAsync();
            _pollFailStreak = 0;
        }
        catch (Exception ex)
        {
            _pollFailStreak++;
            AppLog.Error($"PollStatusAsync ({reason}) fail#{_pollFailStreak}", ex);
            SchedulePollRetry();
        }
        finally
        {
            _pollInFlight = false;
        }
    }

    private void SchedulePollRetry()
    {
        var delayMs = Math.Min(30_000, 3_000 * Math.Max(1, _pollFailStreak));
        _pollRetryTimer.Stop();
        _pollRetryTimer.Interval = delayMs;
        _pollRetryTimer.Start();
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            menu.Items.Add($"Lock: {(_lockActive ? "ON" : "off")} {_lockReason}".Trim());
            menu.Items.Add($"Focus: {(_focusActive ? "ON" : "off")}");
            menu.Items.Add($"On-track: {_scoreText}");
            menu.Items.Add($"Caps: {_capsText}");
            menu.Items.Add($"Habit/penalty: {_habitText}");
            menu.Items.Add($"Foreground: {_foreground.CurrentKey}");
            menu.Items.Add($"Online: {(_api.LastOnline ? "yes" : "no")}");
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Show Anchor", null, (_, _) => ShowShell());
            menu.Items.Add("Refresh status", null, (_, _) => _ = SafePollStatusAsync("menu"));
            var auto2 = new ToolStripMenuItem("Start with Windows") { Checked = _config.Autostart, CheckOnClick = true };
            auto2.CheckedChanged += (_, _) =>
            {
                _config.Autostart = auto2.Checked;
                _config.Save();
                Autostart.SetEnabled(_config.Autostart);
            };
            menu.Items.Add(auto2);
            menu.Items.Add("Exit", null, (_, _) => ExitThread());
        };
        return menu;
    }

    private void OnSecond()
    {
        var now = DateTime.UtcNow;
        var delta = (now - _lastSampleUtc).TotalSeconds;
        _lastSampleUtc = now;
        if (delta > 0 && delta < 5 && !string.IsNullOrWhiteSpace(_foreground.CurrentKey))
        {
            _usage.Add(_foreground.CurrentKey, _foreground.CurrentCategory, delta);
        }

        if (BrowserDomainReader.IsBrowser(_foreground.CurrentProcess))
        {
            _foreground.Refresh(NativeMethods.GetForegroundWindow());
        }

        if (_remainingSeconds is > 0)
            _remainingSeconds--;

        EvaluateOverlay();
        _onTrack.Tick(_overlay);
        UpdateTrayText();
    }

    private async Task PollStatusAsync()
    {
        // Each section is isolated so a bad payload cannot abort the rest of the poll.
        try
        {
            var status = await _api.GetAsync("phone-lock/status");
            if (status is { } s && JsonUtil.IsObject(s))
            {
                ApplyStatus(s);
                _onTrack.ApplyConfig(s);
                _statusOk = true;
            }
            else
            {
                // Failed/empty status — never show overlay from a bad call.
                _statusOk = false;
                HideOverlaySafe();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("PollStatusAsync status", ex);
            _statusOk = false;
            HideOverlaySafe();
            throw;
        }

        try
        {
            var score = await _api.GetAsync("phone-lock/on-track/score");
            if (score is { } sc && JsonUtil.IsObject(sc))
            {
                var pct = JsonUtil.TryDouble(sc, "scorePercent", out var p) ? p : 0;
                var yes = JsonUtil.TryInt(sc, "yesCount", out var y) ? y : 0;
                var miss = JsonUtil.TryInt(sc, "missCount", out var m) ? m : 0;
                _scoreText = $"{pct:0}% (yes {yes}, miss {miss})";
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("PollStatusAsync score", ex);
        }

        try
        {
            var usage = await _api.GetAsync("phone-lock/usage");
            if (usage is { } u && JsonUtil.TryArray(u, "apps", out var apps))
            {
                var parts = new List<string>();
                foreach (var app in JsonUtil.EnumerateArraySafe(apps).Take(4))
                {
                    if (!JsonUtil.IsObject(app)) continue;
                    var label = JsonUtil.TryString(app, "label")
                        ?? JsonUtil.TryString(app, "packageName")
                        ?? "?";
                    var used = JsonUtil.TryDouble(app, "usedMinutes", out var um) ? um : 0;
                    var cap = JsonUtil.TryInt(app, "minutesPerDay", out var mp) ? mp : 0;
                    parts.Add($"{label} {used:0}/{cap}m");
                }

                _capsText = parts.Count == 0 ? "none" : string.Join(", ", parts);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("PollStatusAsync usage", ex);
        }

        try
        {
            var consequence = await _api.GetAsync("phone-lock/consequences");
            if (consequence is { } c && JsonUtil.IsObject(c))
            {
                var active = JsonUtil.TryBool(c, "active", out var a) && a;
                var summary = JsonUtil.TryString(c, "summary");
                _habitText = active ? (summary ?? "active penalty") : "none";
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("PollStatusAsync consequences", ex);
        }

        try
        {
            EvaluateOverlay();
            UpdateTrayText();
        }
        catch (Exception ex)
        {
            AppLog.Error("PollStatusAsync overlay/tray", ex);
        }
    }

    private void ApplyStatus(JsonElement s)
    {
        if (!JsonUtil.IsObject(s)) return;

        try
        {
            _lockActive = JsonUtil.TryBool(s, "lockActive", out var la) && la;
            _lockReason = JsonUtil.TryString(s, "reason") ?? string.Empty;

            if (JsonUtil.TryInt(s, "remainingSeconds", out var rs))
                _remainingSeconds = rs;
            else
                _remainingSeconds = null;

            // Nested objects (activeFocus, todayConsequence, onTrack, …) may be JSON null.
            _focusActive = JsonUtil.TryObject(s, "activeFocus", out var af)
                && JsonUtil.TryBool(af, "active", out var active)
                && active;

            _allowlist = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (JsonUtil.TryArray(s, "allowlistPackages", out var al))
            {
                foreach (var p in JsonUtil.EnumerateArraySafe(al))
                {
                    if (p.ValueKind != JsonValueKind.String) continue;
                    string? v;
                    try { v = p.GetString(); }
                    catch (InvalidOperationException) { continue; }
                    if (!string.IsNullOrWhiteSpace(v)) _allowlist.Add(v!);
                }
            }

            _capLocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (JsonUtil.TryArray(s, "capLockedPackages", out var cl))
            {
                foreach (var p in JsonUtil.EnumerateArraySafe(cl))
                {
                    if (p.ValueKind != JsonValueKind.String) continue;
                    string? v;
                    try { v = p.GetString(); }
                    catch (InvalidOperationException) { continue; }
                    if (!string.IsNullOrWhiteSpace(v)) _capLocked.Add(v!);
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("ApplyStatus", ex);
        }
    }

    private void EvaluateOverlay()
    {
        // Never on startup / never without a successful status snapshot.
        if (!_statusOk)
        {
            HideOverlaySafe();
            return;
        }

        var key = _foreground.CurrentKey;
        var allowlisted = !string.IsNullOrEmpty(key) && (
            _allowlist.Contains(key)
            || _allowlist.Contains(_foreground.CurrentProcess)
            || _allowlist.Contains(_foreground.CurrentProcess + ".exe"));

        var capHit = !string.IsNullOrEmpty(key) && _capLocked.Contains(key);

        // Overlay only for a clear, server-backed lock reason — not blank/unknown.
        string? reason = null;
        int? remaining = _remainingSeconds;
        if (_lockActive && !string.IsNullOrWhiteSpace(_lockReason))
            reason = _lockReason.Trim();
        else if (_focusActive)
            reason = "Focus session";
        else if (capHit)
            reason = $"Daily cap exceeded ({key})";

        var shouldBlock = !allowlisted && reason != null;

        if (shouldBlock)
        {
            if (!_overlay.Visible)
            {
                _overlay.BeginShowCycle();
                _overlay.Show();
            }

            _overlay.UpdateContent(reason!, remaining);

            // Soft topmost once per evaluation — no Alt+Tab-hiding styles.
            try
            {
                NativeMethods.SetWindowPos(
                    _overlay.Handle,
                    NativeMethods.HWND_TOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
            }
            catch (Exception ex)
            {
                AppLog.Error("EvaluateOverlay SetWindowPos", ex);
            }
        }
        else
        {
            HideOverlaySafe();
        }
    }

    private void HideOverlaySafe()
    {
        if (!_overlay.Visible) return;
        try { _overlay.Hide(); }
        catch (Exception ex) { AppLog.Error("HideOverlaySafe", ex); }
    }

    private async Task<bool> TryUnlockWithCodeAsync(string code)
    {
        // Never log the code value.
        try
        {
            var result = await _api.PostAsync("phone-lock/unlock", new Dictionary<string, object?>
            {
                ["override"] = false,
                ["code"] = code,
                ["source"] = "desktop_overlay"
            }).ConfigureAwait(true);
            if (result is { } s && JsonUtil.IsObject(s))
            {
                ApplyStatus(s);
                _statusOk = true;
                EvaluateOverlay();
                return !_lockActive;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("TryUnlockWithCodeAsync", ex);
        }

        return false;
    }

    private async Task<bool> TryEmergencyPassAsync()
    {
        try
        {
            var result = await _api.PostAsync("phone-lock/emergency-pass", new
            {
                source = "desktop_overlay",
                note = "desktop emergency pass"
            }).ConfigureAwait(true);
            if (result is { } s && JsonUtil.IsObject(s))
            {
                ApplyStatus(s);
                _statusOk = true;
                EvaluateOverlay();
                return !_lockActive;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("TryEmergencyPassAsync", ex);
        }

        return false;
    }

    private async Task FlushUsageAsync()
    {
        var live = _usage.DrainLive();
        var offline = _usage.TakeOffline();
        var merged = new List<object>();
        if (offline.Count > 0)
        {
            foreach (var row in offline)
            {
                if (row.TryGetValue("key", out var k) && k != null)
                {
                    merged.Add(new
                    {
                        key = k.ToString(),
                        category = row.TryGetValue("category", out var c) ? c?.ToString() : "process",
                        seconds = row.TryGetValue("seconds", out var s) && s != null
                            ? Convert.ToDouble(s.ToString())
                            : 0
                    });
                }
            }
        }

        merged.AddRange(live);
        if (merged.Count == 0) return;

        var result = await _api.PostAsync("phone-lock/usage/report", new
        {
            deviceId = _config.DeviceId,
            platform = "windows",
            items = merged
        });

        if (result == null)
        {
            _usage.PersistOffline(merged);
        }
    }

    private void UpdateTrayText()
    {
        var lockBit = _lockActive ? "LOCK" : "ok";
        _traySummary = $"Anchor [{lockBit}] score {_scoreText}";
        _tray.Text = _traySummary.Length <= 63 ? _traySummary : _traySummary[..63];
    }

    protected override void ExitThreadCore()
    {
        _secondTimer.Stop();
        _statusTimer.Stop();
        _usageTimer.Stop();
        _pollRetryTimer.Stop();
        _foreground.Dispose();
        _overlay.Close();
        _tray.Visible = false;
        _tray.Dispose();
        try
        {
            if (_shell != null)
            {
                var shell = _shell;
                _shell = null;
                void CloseShell() => shell.ForceClose();
                if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == true)
                    CloseShell();
                else
                    System.Windows.Application.Current?.Dispatcher.Invoke(CloseShell);
            }
        }
        catch (Exception ex) { AppLog.Error("shell dispose", ex); }
        _ = _dataHub.DisposeAsync();
        base.ExitThreadCore();
    }
}

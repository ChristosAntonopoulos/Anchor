using System.Text.Json;
using Anchor.Desktop.Core;
using Anchor.Desktop.Host;
using Anchor.Desktop.Launcher;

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
    private readonly PinStore _pins;
    private readonly QuickAddTaskService _quickAdd;
    private readonly HabitCheckOffService _habitCheck;
    private readonly TaskCheckOffService _taskCheck;
    private readonly ScheduleChecklistCheckOffService _scheduleChecklist;
    private readonly HomeLayerController _home;
    private RoutineReminderService? _routineReminders;
    private FocusTimerService? _focusTimer;
    private AppLauncherHotkeyService? _appLauncher;
    private StagedUpdateService? _stagedUpdate;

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
    private bool _overlayUserDismissed;
    private readonly System.Windows.Forms.Timer _pollRetryTimer = new() { Interval = 3_000 };
    private EmergencyExitHotkey? _emergencyExit;
    private int _emergencyExitStarted;
    private HangWatchdog? _hangWatchdog;

    public TrayAppContext()
    {
        _config = AppConfig.Load();
        _api = new ApiClient(_config);
        _onTrack = new OnTrackService(_api, _config);
        _dataHub = new DataHub(_api);
        _layouts = new LayoutService(_api);
        _pins = new PinStore(_api);
        _quickAdd = new QuickAddTaskService(_api, _dataHub);
        _habitCheck = new HabitCheckOffService(_api, _dataHub);
        _taskCheck = new TaskCheckOffService(_api, _dataHub);
        _scheduleChecklist = new ScheduleChecklistCheckOffService(_api, _dataHub);
        _home = new HomeLayerController(
            _api,
            _layouts,
            _registry,
            _dataHub,
            _bus,
            _pins,
            _quickAdd,
            _habitCheck,
            _taskCheck,
            _scheduleChecklist,
            _foreground,
            () =>
            {
                if (_foreground.CurrentPid <= 0) return null;
                return AppLauncher.GetProcessImagePath(_foreground.CurrentPid);
            },
            Program.TrayOnlyStart,
            Program.TrayOnlyStartReason);

        // Autostart only when config says true — never re-add Run key when false.
        if (_config.Autostart)
            Autostart.SetEnabled(true);
        else
            Autostart.SetEnabled(false);

        _overlay.UnlockWithCodeRequested += TryUnlockWithCodeAsync;
        _overlay.EmergencyPassRequested += TryEmergencyPassAsync;
        _overlay.DismissRequested += OnOverlayDismissed;
        _overlay.FailsafeHideRequested += () =>
        {
            AppLog.Info("Overlay failsafe hide — clearing local lock display state");
            _statusOk = false;
        };

        _tray = new NotifyIcon
        {
            Icon = AppIcon.WinForms,
            Visible = true,
            Text = "Anchor Desktop"
        };
        _tray.ContextMenuStrip = BuildMenu();
        _tray.DoubleClick += (_, _) => _home.ShowHomeFromTray();
        _emergencyExit = new EmergencyExitHotkey(EmergencyExitNow);
        _hangWatchdog = new HangWatchdog();
        _hangWatchdog.Start();

        // Safe-mode must not schedule or show routine reminder balloons.
        if (!Program.SafeMode)
            _routineReminders = new RoutineReminderService(_api, _tray, Program.SafeCli, Program.ShiftHeldAtStart);

        // Safe-mode must not offer or start the local focus timer.
        if (!Program.SafeMode)
            _focusTimer = new FocusTimerService(_api, _tray, Program.SafeCli, Program.ShiftHeldAtStart);

        // Safe-mode must not register the launcher hotkey or open the launcher.
        if (!Program.SafeMode)
            _appLauncher = new AppLauncherHotkeyService(_api, _pins, Program.SafeCli, Program.ShiftHeldAtStart);

        // Safe-mode must not check, download, or apply a staged update.
        if (!Program.SafeMode)
            _stagedUpdate = new StagedUpdateService(_api, _config, _tray, Program.SafeCli, Program.ShiftHeldAtStart);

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
        _ = _home.StartAsync();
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
        ApplyTrayMenuLabelFont(menu);
        TrayMenuStyle.ApplyDarkTheme(menu);
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Pin, $"Lock: {(_lockActive ? "ON" : "off")} {_lockReason}".Trim(), "•"));
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Play, $"Focus: {(_focusActive ? "ON" : "off")}", "•"));
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.CheckMark, $"On-track: {_scoreText}", "•"));
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Settings, $"Caps: {_capsText}", "•"));
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Calendar, $"Habit/penalty: {_habitText}", "•"));
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.OpenFile, $"Foreground: {_foreground.CurrentKey}", "•"));
            menu.Items.Add(UiGlyphs.Tray(
                _api.LastOnline ? UiGlyphs.Cloud : UiGlyphs.CloudOffline,
                $"Online: {(_api.LastOnline ? "yes" : "no")}",
                _api.LastOnline ? "✓" : "!"));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Home, "Show home", "⌂"), null, (_, _) => _home.ShowHomeFromTray());
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Cancel, "Exit home layer", "×"), null, (_, _) => _home.ExitHomeLayer());
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.OpenFolder, "Show Anchor", "▣"), null, (_, _) => _home.ShowWindowMode());
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Pin, "Pin current app", "*"), null, (_, _) => _ = _home.PinCurrentAppAsync());
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Add, "Quick add task", "+"), null, (_, _) => _home.OpenQuickAdd());
            if (_appLauncher is { Enabled: true })
                menu.Items.Add(UiGlyphs.Tray(UiGlyphs.OpenFile, LauncherHotkeyPolicy.OpenMenuText, ">"), null, (_, _) => OpenAppLauncher());
            if (_focusTimer is { Enabled: true })
            {
                if (_focusTimer.Running)
                    menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Cancel, FocusTimerPolicy.StopMenuText, "×"), null, (_, _) => StopFocusTimer());
                else
                    menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Clock, FocusTimerPolicy.StartMenuText, "◷"), null, (_, _) => StartFocusTimer());
            }
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.Refresh, "Refresh status", "↻"), null, (_, _) => _ = SafePollStatusAsync("menu"));
            var auto2 = new ToolStripMenuItem(UiGlyphs.Tray(UiGlyphs.Settings, "Start with Windows", "⚙"))
            {
                Checked = _config.Autostart,
                CheckOnClick = true
            };
            auto2.CheckedChanged += (_, _) =>
            {
                _config.Autostart = auto2.Checked;
                _config.Save();
                Autostart.SetEnabled(_config.Autostart);
            };
            menu.Items.Add(auto2);
            var lockOptIn = new ToolStripMenuItem(UiGlyphs.Tray(UiGlyphs.Pin, "Enforce PC lock", "🔒"))
            {
                Checked = _config.DesktopLockEnforcement,
                CheckOnClick = true
            };
            lockOptIn.CheckedChanged += (_, _) =>
            {
                _config.DesktopLockEnforcement = lockOptIn.Checked;
                _config.Save();
                if (!_config.DesktopLockEnforcement)
                    HideOverlaySafe();
                else
                    EvaluateOverlay();
            };
            menu.Items.Add(lockOptIn);
            menu.Items.Add(UiGlyphs.Tray(UiGlyphs.PowerButton, "Exit  (Ctrl+Alt+Shift+Q)", "⏻"), null, (_, _) => ExitThread());
        };
        return menu;
    }

    private static void ApplyTrayMenuLabelFont(ContextMenuStrip menu)
    {
        try
        {
            menu.Font = new Font(TrayMenuFonts.LabelFontName, TrayMenuFonts.LabelFontSize);
            if (TrayMenuFonts.IsIconFontName(menu.Font.Name))
                menu.Font = SystemFonts.MenuFont ?? Control.DefaultFont;
        }
        catch (Exception ex)
        {
            AppLog.Error("ApplyTrayMenuLabelFont", ex);
        }
    }

    private void OnSecond()
    {
        try { _hangWatchdog?.Pulse(); }
        catch (Exception ex) { AppLog.Error("HangWatchdog.Pulse", ex); }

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
        try { _onTrack.Tick(); }
        catch (Exception ex) { AppLog.Error("OnTrack.Tick", ex); }
        try { _routineReminders?.Tick(DateTime.Now); }
        catch (Exception ex) { AppLog.Error("RoutineReminder.Tick", ex); }
        try { _focusTimer?.Tick(); }
        catch (Exception ex) { AppLog.Error("FocusTimer.Tick", ex); }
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
        if (PcSafety.ShouldClearDismiss(shouldBlock))
            _overlayUserDismissed = false;

        if (PcSafety.MayShowLockOverlay(
                _config.DesktopLockEnforcement,
                _statusOk,
                shouldBlock,
                _overlayUserDismissed))
        {
            var alreadyVisible = _overlay.Visible;
            if (!alreadyVisible)
            {
                _overlay.BeginShowCycle();
                _overlay.Show();
            }

            _overlay.UpdateContent(reason!, remaining);

            // Soft topmost once on first show — never a 1s HWND_TOPMOST hammer.
            if (PcSafety.ShouldRaiseLockOverlayTopmost(alreadyVisible))
            {
                try
                {
                    NativeMethods.SetWindowPos(
                        _overlay.Handle,
                        NativeMethods.HWND_TOPMOST,
                        0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE
                        | NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOACTIVATE);
                }
                catch (Exception ex)
                {
                    AppLog.Error("EvaluateOverlay SetWindowPos", ex);
                }
            }
        }
        else
        {
            HideOverlaySafe();
        }
    }

    private void OnOverlayDismissed()
    {
        _overlayUserDismissed = true;
        AppLog.Info("Overlay dismissed by user — PC stays usable until the lock condition clears");
        HideOverlaySafe();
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
        var text = _focusTimer?.FormatTrayText(_traySummary) ?? _traySummary;
        _tray.Text = text.Length <= 63 ? text : text[..63];
    }

    private void StartFocusTimer()
    {
        try { _focusTimer?.RequestStart(); }
        catch (Exception ex) { AppLog.Error("StartFocusTimer", ex); }
    }

    private void StopFocusTimer()
    {
        try { _focusTimer?.Stop(); }
        catch (Exception ex) { AppLog.Error("StopFocusTimer", ex); }
        UpdateTrayText();
    }

    private void OpenAppLauncher()
    {
        try { _appLauncher?.OpenFromTray(); }
        catch (Exception ex) { AppLog.Error("OpenAppLauncher", ex); }
    }

    /// <summary>
    /// Ctrl+Alt+Shift+Q: hide any cover immediately and end the process.
    /// A 1.5s failsafe still exits if graceful shutdown hangs.
    /// </summary>
    private void EmergencyExitNow()
    {
        if (Interlocked.Exchange(ref _emergencyExitStarted, 1) != 0) return;

        AppLog.Info("Ctrl+Alt+Shift+Q — closing Anchor Desktop immediately");
        try { HideOverlaySafe(); } catch { /* ignore */ }
        try { _overlay.Hide(); } catch { /* ignore */ }
        try { _home.ExitHomeLayer(); } catch { /* ignore */ }
        try { _focusTimer?.Stop(); } catch { /* ignore */ }
        try { _appLauncher?.Dispose(); } catch { /* ignore */ }
        _appLauncher = null;

        _ = Task.Run(async () =>
        {
            try { await Task.Delay(1500).ConfigureAwait(false); }
            catch { /* ignore */ }
            try { Environment.Exit(0); }
            catch { /* ignore */ }
        });

        try { ExitThread(); }
        catch (Exception ex)
        {
            AppLog.Error("EmergencyExitNow", ex);
            try { Environment.Exit(0); } catch { /* ignore */ }
        }
    }

    protected override void ExitThreadCore()
    {
        _secondTimer.Stop();
        _statusTimer.Stop();
        _usageTimer.Stop();
        _pollRetryTimer.Stop();
        try { _emergencyExit?.Dispose(); }
        catch (Exception ex) { AppLog.Error("emergency hotkey dispose", ex); }
        _emergencyExit = null;
        try { _hangWatchdog?.Dispose(); }
        catch (Exception ex) { AppLog.Error("hang watchdog dispose", ex); }
        _hangWatchdog = null;
        _foreground.Dispose();
        try { _onTrack.Dispose(); }
        catch (Exception ex) { AppLog.Error("on-track dispose", ex); }
        _overlay.Close();
        try { _routineReminders?.Dispose(); }
        catch (Exception ex) { AppLog.Error("routine reminders dispose", ex); }
        _routineReminders = null;
        try { _focusTimer?.Dispose(); }
        catch (Exception ex) { AppLog.Error("focus timer dispose", ex); }
        _focusTimer = null;
        try { _appLauncher?.Dispose(); }
        catch (Exception ex) { AppLog.Error("app launcher dispose", ex); }
        _appLauncher = null;
        try { _stagedUpdate?.Dispose(); }
        catch (Exception ex) { AppLog.Error("staged update dispose", ex); }
        _stagedUpdate = null;
        _tray.Visible = false;
        _tray.Dispose();
        try { _home.Dispose(); }
        catch (Exception ex) { AppLog.Error("home dispose", ex); }
        _ = _dataHub.DisposeAsync();
        base.ExitThreadCore();
    }
}

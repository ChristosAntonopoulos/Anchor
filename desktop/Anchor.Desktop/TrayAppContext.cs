using System.Text.Json;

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

    public TrayAppContext()
    {
        _config = AppConfig.Load();
        _api = new ApiClient(_config);
        _onTrack = new OnTrackService(_api, _config);

        if (_config.Autostart)
            Autostart.SetEnabled(true);

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Visible = true,
            Text = "Anchor Desktop"
        };
        _tray.ContextMenuStrip = BuildMenu();

        _foreground.SyncContext = SynchronizationContext.Current;
        _foreground.Start();
        _foreground.Changed += () => EvaluateOverlay();

        _secondTimer.Tick += (_, _) => OnSecond();
        _statusTimer.Tick += async (_, _) => await PollStatusAsync();
        _usageTimer.Tick += async (_, _) => await FlushUsageAsync();

        _secondTimer.Start();
        _statusTimer.Start();
        _usageTimer.Start();

        _ = PollStatusAsync();
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Refresh status", null, async (_, _) => await PollStatusAsync());
        menu.Items.Add(new ToolStripSeparator());
        var autostart = new ToolStripMenuItem("Start with Windows") { Checked = _config.Autostart, CheckOnClick = true };
        autostart.CheckedChanged += (_, _) =>
        {
            _config.Autostart = autostart.Checked;
            _config.Save();
            Autostart.SetEnabled(_config.Autostart);
        };
        menu.Items.Add(autostart);
        menu.Items.Add("Exit", null, (_, _) => ExitThread());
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
            menu.Items.Add("Refresh status", null, async (_, _) => await PollStatusAsync());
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

        // Re-read browser domain periodically while Chrome/Edge stay focused.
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
        var status = await _api.GetAsync("phone-lock/status");
        if (status is { } s)
        {
            ApplyStatus(s);
            _onTrack.ApplyConfig(s);
        }

        var score = await _api.GetAsync("phone-lock/on-track/score");
        if (score is { } sc)
        {
            var pct = sc.TryGetProperty("scorePercent", out var p) ? p.GetDouble() : 0;
            var yes = sc.TryGetProperty("yesCount", out var y) ? y.GetInt32() : 0;
            var miss = sc.TryGetProperty("missCount", out var m) ? m.GetInt32() : 0;
            _scoreText = $"{pct:0}% (yes {yes}, miss {miss})";
        }

        var usage = await _api.GetAsync("phone-lock/usage");
        if (usage is { } u && u.TryGetProperty("apps", out var apps) && apps.ValueKind == JsonValueKind.Array)
        {
            var parts = new List<string>();
            foreach (var app in apps.EnumerateArray().Take(4))
            {
                var label = app.TryGetProperty("label", out var l) ? l.GetString() : app.GetProperty("packageName").GetString();
                var used = app.TryGetProperty("usedMinutes", out var um) ? um.GetDouble() : 0;
                var cap = app.TryGetProperty("minutesPerDay", out var mp) ? mp.GetInt32() : 0;
                parts.Add($"{label} {used:0}/{cap}m");
            }

            _capsText = parts.Count == 0 ? "none" : string.Join(", ", parts);
        }

        var consequence = await _api.GetAsync("phone-lock/consequences");
        if (consequence is { } c)
        {
            var active = c.TryGetProperty("active", out var a) && a.GetBoolean();
            var summary = c.TryGetProperty("summary", out var sum) ? sum.GetString() : null;
            _habitText = active ? (summary ?? "active penalty") : "none";
        }

        EvaluateOverlay();
        UpdateTrayText();
    }

    private void ApplyStatus(JsonElement s)
    {
        _lockActive = s.TryGetProperty("lockActive", out var la) && la.GetBoolean();
        _lockReason = s.TryGetProperty("reason", out var r) ? r.GetString() ?? string.Empty : string.Empty;
        if (s.TryGetProperty("remainingSeconds", out var rs) && rs.ValueKind == JsonValueKind.Number)
            _remainingSeconds = rs.GetInt32();
        else
            _remainingSeconds = null;

        _focusActive = s.TryGetProperty("activeFocus", out var af)
            && af.ValueKind == JsonValueKind.Object
            && af.TryGetProperty("active", out var active)
            && active.GetBoolean();

        _allowlist = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (s.TryGetProperty("allowlistPackages", out var al) && al.ValueKind == JsonValueKind.Array)
        {
            foreach (var p in al.EnumerateArray())
            {
                var v = p.GetString();
                if (!string.IsNullOrWhiteSpace(v)) _allowlist.Add(v!);
            }
        }

        _capLocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (s.TryGetProperty("capLockedPackages", out var cl) && cl.ValueKind == JsonValueKind.Array)
        {
            foreach (var p in cl.EnumerateArray())
            {
                var v = p.GetString();
                if (!string.IsNullOrWhiteSpace(v)) _capLocked.Add(v!);
            }
        }
    }

    private void EvaluateOverlay()
    {
        var key = _foreground.CurrentKey;
        var allowlisted = !string.IsNullOrEmpty(key) && (
            _allowlist.Contains(key)
            || _allowlist.Contains(_foreground.CurrentProcess)
            || _allowlist.Contains(_foreground.CurrentProcess + ".exe"));

        var capHit = !string.IsNullOrEmpty(key) && _capLocked.Contains(key);
        var shouldBlock = !allowlisted && (_lockActive || _focusActive || capHit);

        if (shouldBlock)
        {
            var reason = _lockActive
                ? _lockReason
                : _focusActive
                    ? "Focus session"
                    : $"Daily cap exceeded ({key})";
            _overlay.UpdateContent(reason, _remainingSeconds);
            if (!_overlay.Visible)
            {
                _overlay.Show();
            }

            NativeMethods.SetWindowPos(_overlay.Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
        }
        else if (_overlay.Visible)
        {
            _overlay.Hide();
        }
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
        _foreground.Dispose();
        _overlay.Close();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}

using System.Text.Json;
using Microsoft.Win32;
using Anchor.Desktop.Core;
using Anchor.Desktop.Launcher;

namespace Anchor.Desktop.Host;

/// <summary>
/// Owns home-layer lifecycle: shell-config, attach/fallback, crash guard, kill switches, health.
/// </summary>
internal sealed class HomeLayerController : IDisposable
{
    private static string DataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AnchorDesktop");
    private static string HomeOffPath => Path.Combine(DataDir, "home.off");
    private static string StartingMarker => Path.Combine(DataDir, "home.starting");
    private static string CrashCountPath => Path.Combine(DataDir, "home.crashcount");

    private readonly ApiClient _api;
    private readonly LayoutService _layouts;
    private readonly WidgetRegistry _registry;
    private readonly DataHub _dataHub;
    private readonly MessageBus _bus;
    private readonly PinStore _pins;
    private readonly QuickAddTaskService _quickAdd;
    private readonly HabitCheckOffService _habitCheck;
    private readonly TaskCheckOffService _taskCheck;
    private readonly ScheduleChecklistCheckOffService _scheduleChecklist;
    private QuickAddTaskWindow? _quickAddWindow;
    private readonly ForegroundTracker _foreground;
    private readonly Func<string?> _foregroundProcessPath;
    private readonly ShellEvents _events = new();
    private readonly DesktopAttacher _attacher = new();
    private readonly System.Windows.Forms.Timer _healthTimer = new();
    private readonly System.Windows.Forms.Timer _bottomTimer = new() { Interval = 2_000 };
    private readonly System.Windows.Forms.Timer _configTimer = new() { Interval = 60_000 };

    private readonly List<HomeLayerWindow> _homes = new();
    private HomeLayerWindow? PrimaryHome => _homes.FirstOrDefault();
    private ShellWindow? _shellWindow;
    private bool _trayOnlyStart;
    private string _trayOnlyStartReason = "--no-home";
    private bool _disposed;
    private bool _userExitedHome;
    private int _startupDelaySec = 2;
    private int _layoutPollSec = 60;
    private int _healthCheckSec = 30;
    private bool _homeEnabled = true;
    private string _mode = "home"; // home | window | tray
    private string _attach = "auto";
    private string _fallback = "bottom"; // bottom | window | tray
    private string _monitors = "primary";
    private bool _dockEnabled = true;
    private bool _shellKiosk;
    private DateTime _healthySinceUtc = DateTime.MinValue;

    public bool HomeVisible => PrimaryHome != null && PrimaryHome.IsVisible;
    public bool WindowModeVisible => _shellWindow != null && _shellWindow.IsVisible;

    public HomeLayerController(
        ApiClient api,
        LayoutService layouts,
        WidgetRegistry registry,
        DataHub dataHub,
        MessageBus bus,
        PinStore pins,
        QuickAddTaskService quickAdd,
        HabitCheckOffService habitCheck,
        TaskCheckOffService taskCheck,
        ScheduleChecklistCheckOffService scheduleChecklist,
        ForegroundTracker foreground,
        Func<string?> foregroundProcessPath,
        bool trayOnlyStart,
        string? trayOnlyStartReason = null)
    {
        _api = api;
        _layouts = layouts;
        _registry = registry;
        _dataHub = dataHub;
        _bus = bus;
        _pins = pins;
        _quickAdd = quickAdd;
        _habitCheck = habitCheck;
        _taskCheck = taskCheck;
        _scheduleChecklist = scheduleChecklist;
        _foreground = foreground;
        _foregroundProcessPath = foregroundProcessPath;
        _trayOnlyStart = trayOnlyStart;
        if (!string.IsNullOrWhiteSpace(trayOnlyStartReason))
            _trayOnlyStartReason = trayOnlyStartReason!;

        _events.TaskbarCreated += () => _ = OnTaskbarCreatedAsync();
        _events.DisplayChanged += () => SafeDispatch(RepositionMonitors);
        _events.DpiChanged += () => SafeDispatch(RepositionMonitors);
        _events.PowerResume += () => _ = OnPowerResumeAsync();

        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        _healthTimer.Tick += (_, _) => SafeDispatch(RunHealthCheck);
        _bottomTimer.Tick += (_, _) => SafeDispatch(MaintainBottomZOrder);
        _configTimer.Tick += (_, _) => _ = RefreshConfigAsync();
    }

    public async Task StartAsync()
    {
        try
        {
            await LoadShellConfigAsync().ConfigureAwait(true);
            if (_startupDelaySec > 0)
                await Task.Delay(TimeSpan.FromSeconds(_startupDelaySec)).ConfigureAwait(true);

            if (ShouldStayTrayOnly(out var reason))
            {
                AppLog.Info($"HomeLayer: tray-only ({reason})");
                return;
            }

            await ShowConfiguredModeAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Error("HomeLayerController.StartAsync", ex);
            // Failure → tray only
            CloseHome();
        }
        finally
        {
            _configTimer.Interval = Math.Max(15_000, _layoutPollSec * 1000);
            _configTimer.Start();
        }
    }

    private bool ShouldStayTrayOnly(out string reason)
    {
        if (_trayOnlyStart) { reason = _trayOnlyStartReason; return true; }
        if (File.Exists(HomeOffPath)) { reason = "home.off"; return true; }
        if (!_homeEnabled) { reason = "shell-config homeLayer.enabled=false"; return true; }
        if (_userExitedHome) { reason = "user exited"; return true; }
        if (string.Equals(_mode, "tray", StringComparison.OrdinalIgnoreCase)) { reason = "mode=tray"; return true; }

        // Crash guard
        try
        {
            Directory.CreateDirectory(DataDir);
            if (File.Exists(StartingMarker))
            {
                var count = 1;
                if (File.Exists(CrashCountPath)
                    && int.TryParse(File.ReadAllText(CrashCountPath).Trim(), out var c))
                    count = c + 1;
                File.WriteAllText(CrashCountPath, count.ToString());
                AppLog.Info($"HomeLayer crash guard: consecutive fails={count}");
                if (count >= 2)
                {
                    reason = "crash guard";
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("crash guard read", ex);
        }

        reason = "";
        return false;
    }

    private async Task ShowConfiguredModeAsync()
    {
        if (string.Equals(_mode, "window", StringComparison.OrdinalIgnoreCase))
        {
            ShowWindowMode();
            return;
        }

        // mode=home
        await ShowHomeAsync().ConfigureAwait(true);
    }

    public async Task ShowHomeAsync()
    {
        try
        {
            _userExitedHome = false;
            MarkStarting();
            CloseWindowMode();
            CloseHome();

            var monitors = PickMonitors();
            if (monitors.Count == 0)
            {
                AppLog.Info("HomeLayer: no monitor — tray fallback");
                return;
            }

            var attachMode = ParseAttach(_attach);
            var anyBottom = false;
            var primaryOk = false;

            for (var i = 0; i < monitors.Count; i++)
            {
                var monitor = monitors[i];
                var isPrimary = i == 0;
                HomeLayerWindow? created = null;

                void Create()
                {
                    created = new HomeLayerWindow(_layouts, _registry, _dataHub, _bus, _pins, _quickAdd, _habitCheck, _taskCheck, _scheduleChecklist);
                    created.ExitHomeRequested += ExitHomeLayer;
                    created.ShownAndRendered += OnHomeShownAndRendered;
                    if (isPrimary)
                        created.PinDock.PinCurrentAppRequested += () => _ = PinCurrentAppAsync();
                    System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(created);
                    _homes.Add(created);
                }

                if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == true)
                    Create();
                else
                    System.Windows.Application.Current?.Dispatcher.Invoke(Create);

                if (created == null) continue;

                created.Show();
                NativeMethods.ShowWindow(created.Hwnd, NativeMethods.SW_SHOWNOACTIVATE);

                var result = created.Attach(attachMode, monitor);
                if (result == DesktopAttacher.AttachResult.Failed && isPrimary)
                {
                    AppLog.Info("HomeLayer: primary attach failed — trying fallback");
                    if (!await ApplyFallbackAsync().ConfigureAwait(true))
                        return;
                    primaryOk = PrimaryHome != null;
                    break;
                }

                if (result == DesktopAttacher.AttachResult.BottomWindow)
                    anyBottom = true;

                if (isPrimary && !created.HealthVerify())
                {
                    AppLog.Info("HomeLayer: verify failed after attach — fallback");
                    if (!await ApplyFallbackAsync().ConfigureAwait(true))
                        return;
                    primaryOk = PrimaryHome != null;
                    break;
                }

                // Primary gets full layout+dock; secondary screens get dock-only (layout.screens missing).
                await created.BootstrapAsync(_layoutPollSec, _dockEnabled, dockOnly: !isPrimary).ConfigureAwait(true);
                if (isPrimary) primaryOk = true;
            }

            if (!primaryOk)
            {
                CloseHome();
                return;
            }

            _healthTimer.Interval = Math.Max(5_000, _healthCheckSec * 1000);
            _healthTimer.Start();
            // Raised Win11 uses HWND_BOTTOM (same as F1) — keep z-order / Win+D recovery alive.
            if (anyBottom || PrimaryHome?.IsBottomMode == true) _bottomTimer.Start();

            _healthySinceUtc = DateTime.UtcNow;
            if (PrimaryHome?.ContentHasRendered == true)
                ClearStartingMarkerIfHealthy();
            // Safety net if ContentRendered was missed.
            _ = Task.Run(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
                ClearStartingMarkerIfHealthy();
            });
        }
        catch (Exception ex)
        {
            AppLog.Error("ShowHomeAsync", ex);
            CloseHome();
        }
    }

    private async Task<bool> ApplyFallbackAsync()
    {
        var fb = (_fallback ?? "bottom").Trim().ToLowerInvariant();
        if (fb is "window")
        {
            CloseHome();
            ShowWindowMode();
            return true;
        }

        if (fb is "tray")
        {
            CloseHome();
            AppLog.Info("HomeLayer: F3 tray fallback");
            return false;
        }

        // F1 bottom_window
        try
        {
            var monitors = PickMonitors();
            if (PrimaryHome == null || monitors.Count == 0)
            {
                CloseHome();
                return false;
            }

            for (var i = 0; i < _homes.Count && i < monitors.Count; i++)
            {
                var home = _homes[i];
                _attacher.Detach(home.Hwnd);
                var r = home.Attach(DesktopAttacher.AttachMode.Bottom, monitors[i]);
                if (r == DesktopAttacher.AttachResult.Failed && i == 0)
                {
                    CloseHome();
                    AppLog.Info("HomeLayer: F1 failed — F3 tray");
                    return false;
                }
            }

            _bottomTimer.Start();
            if (PrimaryHome != null && !PrimaryHome.HealthVerify() && PrimaryHome.VerifyFailCount >= 2)
            {
                CloseHome();
                AppLog.Info("HomeLayer: verify failed twice — F3 tray");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("ApplyFallbackAsync", ex);
            CloseHome();
            return false;
        }
    }

    public void ShowWindowMode()
    {
        try
        {
            void Open()
            {
                if (_shellWindow == null)
                {
                    _shellWindow = new ShellWindow(_layouts, _registry, _dataHub, _bus, _quickAdd, _habitCheck, _taskCheck, _scheduleChecklist);
                    _shellWindow.CloseToTrayRequested += () => AppLog.Info("Shell hidden to tray");
                    System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(_shellWindow);
                    _ = BootstrapShellAsync(_shellWindow);
                }

                _shellWindow.ApplyShellConfig(_shellKiosk);
                _shellWindow.Topmost = false;
                if (!_shellWindow.IsVisible)
                    _shellWindow.Show();
                if (!_shellKiosk && _shellWindow.WindowState == System.Windows.WindowState.Minimized)
                    _shellWindow.WindowState = System.Windows.WindowState.Normal;
                _shellWindow.Activate();
                _shellWindow.Resume();
            }

            if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == true)
                Open();
            else
                System.Windows.Application.Current?.Dispatcher.Invoke(Open);
        }
        catch (Exception ex)
        {
            AppLog.Error("ShowWindowMode", ex);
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

    public void ExitHomeLayer()
    {
        _userExitedHome = true;
        CloseHome();
        AppLog.Info("HomeLayer: user Exit home layer");
    }

    public void ShowHomeFromTray()
    {
        _userExitedHome = false;
        _ = ShowConfiguredModeAsync();
    }

    /// <summary>
    /// Open the same dismissible quick-add input used on home/window.
    /// Tray-only uses a small non-TopMost window with that input.
    /// </summary>
    public void OpenQuickAdd()
    {
        try
        {
            void Open()
            {
                if (WindowModeVisible)
                {
                    _shellWindow?.Activate();
                    _bus.Publish(QuickAddTaskPolicy.OpenTopic);
                    return;
                }

                if (HomeVisible)
                {
                    _bus.Publish(QuickAddTaskPolicy.OpenTopic);
                    return;
                }

                _quickAddWindow ??= new QuickAddTaskWindow(_quickAdd);
                System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(_quickAddWindow);
                _quickAddWindow.Topmost = false;
                _quickAddWindow.ShowInput();
            }

            if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == true)
                Open();
            else
                System.Windows.Application.Current?.Dispatcher.Invoke(Open);
        }
        catch (Exception ex)
        {
            AppLog.Error("OpenQuickAdd", ex);
        }
    }

    public async Task PinCurrentAppAsync()
    {
        try
        {
            var path = _foregroundProcessPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                AppLog.Info("Pin current app: no path");
                return;
            }

            var name = Path.GetFileNameWithoutExtension(path) ?? "";
            if (name.Equals("Anchor.Desktop", StringComparison.OrdinalIgnoreCase)
                || name.Equals("explorer", StringComparison.OrdinalIgnoreCase))
            {
                AppLog.Info("Pin current app: skipped self/explorer");
                return;
            }

            if (PrimaryHome != null)
                await PrimaryHome.PinDock.PinPathAsync(path!).ConfigureAwait(true);
            else
            {
                var pin = new PinDto
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Label = name,
                    Kind = "exe",
                    Target = path!,
                    AddedBy = "user"
                };
                await _pins.AppendAsync(pin).ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("PinCurrentAppAsync", ex);
        }
    }

    private async Task LoadShellConfigAsync()
    {
        try
        {
            var cfg = await _api.GetAsync("desktop/shell-config").ConfigureAwait(true);
            if (cfg is { } c && JsonUtil.IsObject(c))
                ApplyShellConfig(c);
        }
        catch (Exception ex)
        {
            AppLog.Error("LoadShellConfigAsync", ex);
            _shellKiosk = false;
        }
    }

    private async Task RefreshConfigAsync()
    {
        try
        {
            var cfg = await _api.GetAsync("desktop/shell-config").ConfigureAwait(true);
            if (cfg is not { } c || !JsonUtil.IsObject(c)) return;

            var wasEnabled = _homeEnabled;
            var prevMode = _mode;
            ApplyShellConfig(c);

            if (!_homeEnabled && wasEnabled)
            {
                SafeDispatch(CloseHome);
                return;
            }

            if (_homeEnabled && !wasEnabled && !_userExitedHome && !File.Exists(HomeOffPath) && !_trayOnlyStart)
            {
                _ = ShowConfiguredModeAsync();
                return;
            }

            if (!string.Equals(prevMode, _mode, StringComparison.OrdinalIgnoreCase))
            {
                _ = ShowConfiguredModeAsync();
            }

            _dockEnabled = true;
            if (JsonUtil.TryObject(c, "dock", out var dock)
                && JsonUtil.TryBool(dock, "enabled", out var de))
                _dockEnabled = de;
            SafeDispatch(() =>
            {
                foreach (var h in _homes)
                    h.PinDock.SetEnabled(_dockEnabled);
            });
        }
        catch (Exception ex)
        {
            AppLog.Error("RefreshConfigAsync", ex);
        }
    }

    private void ApplyShellConfig(JsonElement c)
    {
        if (JsonUtil.TryInt(c, "startupDelaySec", out var d))
            _startupDelaySec = Math.Clamp(d, 0, 120);
        if (JsonUtil.TryInt(c, "layoutPollSec", out var p))
            _layoutPollSec = Math.Clamp(p, 15, 600);

        _shellKiosk = (JsonUtil.TryBool(c, "fullscreen", out var fs) && fs)
            || (JsonUtil.TryBool(c, "kiosk", out var k) && k);

        if (JsonUtil.TryObject(c, "homeLayer", out var hl))
        {
            if (JsonUtil.TryBool(hl, "enabled", out var en))
                _homeEnabled = en;
            _mode = JsonUtil.TryString(hl, "mode") ?? _mode;
            _attach = JsonUtil.TryString(hl, "attach") ?? _attach;
            _fallback = JsonUtil.TryString(hl, "fallback") ?? _fallback;
            if (JsonUtil.TryInt(hl, "healthCheckSec", out var hc))
                _healthCheckSec = Math.Clamp(hc, 5, 300);
            var mon = JsonUtil.TryString(hl, "monitors");
            if (!string.IsNullOrWhiteSpace(mon))
                _monitors = mon!;
        }

        if (JsonUtil.TryObject(c, "dock", out var dock))
        {
            if (JsonUtil.TryBool(dock, "enabled", out var de))
                _dockEnabled = de;
        }
    }

    private void RunHealthCheck()
    {
        if (PrimaryHome == null) return;
        try
        {
            var monitors = PickMonitors();
            var anyFail = false;
            for (var i = 0; i < _homes.Count; i++)
            {
                var home = _homes[i];
                if (!home.HealthVerify())
                {
                    anyFail = true;
                    AppLog.Info($"HomeLayer health verify fail #{home.VerifyFailCount} screen={i}");
                    if (home.VerifyFailCount >= 2)
                    {
                        _ = ApplyFallbackAsync();
                        return;
                    }

                    if (i < monitors.Count)
                        home.Attach(ParseAttach(_attach), monitors[i]);
                }
            }

            if (!anyFail
                && _healthySinceUtc != DateTime.MinValue
                && (DateTime.UtcNow - _healthySinceUtc).TotalSeconds >= 20)
            {
                ClearStartingMarkerIfHealthy();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("RunHealthCheck", ex);
            CloseHome();
        }
    }

    private void MaintainBottomZOrder()
    {
        if (PrimaryHome == null || !PrimaryHome.IsBottomMode) return;
        try
        {
            // Only push bottom when foreground is the desktop (Progman / WorkerW / DefView owner).
            var fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            var desk = _attacher.FindDesktopHost();
            if (desk == null) return;
            var isDesktop = fg == desk.Progman
                || fg == desk.DefView
                || (desk.WallpaperWorker != IntPtr.Zero && fg == desk.WallpaperWorker)
                || NativeMethods.GetParent(fg) == desk.Progman;
            if (isDesktop)
            {
                foreach (var home in _homes.Where(h => h.IsBottomMode))
                    _attacher.PlaceBottom(home.Hwnd);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("MaintainBottomZOrder", ex);
        }
    }

    private async Task OnTaskbarCreatedAsync()
    {
        try
        {
            await Task.Delay(1500).ConfigureAwait(true);
            if (_userExitedHome || !_homeEnabled || _trayOnlyStart || File.Exists(HomeOffPath))
                return;
            if (PrimaryHome == null || !NativeMethods.IsWindow(PrimaryHome.Hwnd))
            {
                await ShowHomeAsync().ConfigureAwait(true);
                return;
            }

            var monitors = PickMonitors();
            for (var i = 0; i < _homes.Count && i < monitors.Count; i++)
            {
                var home = _homes[i];
                var mode = home.IsBottomMode
                    ? DesktopAttacher.AttachMode.Bottom
                    : ParseAttach(_attach);
                home.Attach(mode, monitors[i]);
                home.HealthVerify();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("OnTaskbarCreatedAsync", ex);
        }
    }

    private async Task OnPowerResumeAsync()
    {
        try
        {
            await Task.Delay(2000).ConfigureAwait(true);
            SafeDispatch(RunHealthCheck);
            try { _dataHub.Resume(); } catch { /* ignore */ }
        }
        catch (Exception ex)
        {
            AppLog.Error("OnPowerResumeAsync", ex);
        }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock)
            _ = OnPowerResumeAsync();
        else if (e.Reason == SessionSwitchReason.SessionLock)
            SafeDispatch(() =>
            {
                foreach (var h in _homes) h.Suspend();
            });
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            _ = OnPowerResumeAsync();
    }

    private void RepositionMonitors()
    {
        if (_homes.Count == 0) return;
        var monitors = PickMonitors();
        for (var i = 0; i < _homes.Count && i < monitors.Count; i++)
            _homes[i].Reposition(monitors[i]);
    }

    private List<DesktopAttacher.MonitorBounds> PickMonitors()
    {
        var all = DesktopAttacher.EnumerateMonitors();
        if (all.Count == 0) return all;

        if (string.Equals(_monitors, "all", StringComparison.OrdinalIgnoreCase))
        {
            // Primary first, then others — one window per monitor.
            return all.OrderByDescending(m => m.Primary).ToList();
        }

        var primary = all.FirstOrDefault(m => m.Primary) ?? all[0];
        // Optional device-name list is not parsed here; unknown values fall back to primary.
        return new List<DesktopAttacher.MonitorBounds> { primary };
    }

    private DesktopAttacher.MonitorBounds? PickPrimaryMonitor()
    {
        var list = PickMonitors();
        return list.Count == 0 ? null : list[0];
    }

    private static DesktopAttacher.AttachMode ParseAttach(string attach) =>
        (attach ?? "auto").Trim().ToLowerInvariant() switch
        {
            "progman" => DesktopAttacher.AttachMode.Progman,
            "workerw" => DesktopAttacher.AttachMode.WorkerW,
            "bottom" => DesktopAttacher.AttachMode.Bottom,
            _ => DesktopAttacher.AttachMode.Auto
        };

    private void OnHomeShownAndRendered()
    {
        // Clear home.starting as soon as the home is shown + rendered (not after a long delay).
        ClearStartingMarkerIfHealthy();
    }

    private void MarkStarting()
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            File.WriteAllText(StartingMarker, DateTime.UtcNow.ToString("O"));
        }
        catch (Exception ex) { AppLog.Error("MarkStarting", ex); }
    }

    private void ClearStartingMarkerIfHealthy()
    {
        try
        {
            if (PrimaryHome == null || !PrimaryHome.IsVisible) return;
            if (File.Exists(StartingMarker))
            {
                File.Delete(StartingMarker);
                AppLog.Info(
                    $"HomeLayer cleared home.starting widgets={PrimaryHome.LastWidgetCount} " +
                    $"pins={PrimaryHome.LastPinCount} rendered={PrimaryHome.ContentHasRendered}");
            }
            if (File.Exists(CrashCountPath))
                File.Delete(CrashCountPath);
        }
        catch (Exception ex) { AppLog.Error("ClearStartingMarker", ex); }
    }

    private void CloseHome()
    {
        _healthTimer.Stop();
        _bottomTimer.Stop();
        try
        {
            var homes = _homes.ToList();
            _homes.Clear();
            void CloseAll()
            {
                foreach (var home in homes)
                {
                    try { home.ForceClose(); }
                    catch (Exception ex) { AppLog.Error("home ForceClose", ex); }
                }
            }

            if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == true)
                CloseAll();
            else
                System.Windows.Application.Current?.Dispatcher.Invoke(CloseAll);
        }
        catch (Exception ex) { AppLog.Error("CloseHome", ex); }
    }

    private void CloseWindowMode()
    {
        try
        {
            if (_shellWindow != null)
            {
                var shell = _shellWindow;
                _shellWindow = null;
                void Close() => shell.ForceClose();
                if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == true)
                    Close();
                else
                    System.Windows.Application.Current?.Dispatcher.Invoke(Close);
            }
        }
        catch (Exception ex) { AppLog.Error("CloseWindowMode", ex); }
    }

    private static void SafeDispatch(Action action)
    {
        try
        {
            if (System.Windows.Application.Current?.Dispatcher.CheckAccess() == true)
                action();
            else if (System.Windows.Application.Current != null)
                System.Windows.Application.Current.Dispatcher.BeginInvoke(action);
            else
                action();
        }
        catch (Exception ex) { AppLog.Error("SafeDispatch", ex); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _healthTimer.Stop();
        _bottomTimer.Stop();
        _configTimer.Stop();
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        CloseHome();
        CloseWindowMode();
        try
        {
            _quickAddWindow?.ForceClose();
        }
        catch { /* ignore */ }
        _quickAddWindow = null;
        _events.Dispose();
    }
}

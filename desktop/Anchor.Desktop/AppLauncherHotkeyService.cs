using Anchor.Desktop.Core;
using Anchor.Desktop.Host;
using Anchor.Desktop.Launcher;

namespace Anchor.Desktop;

/// <summary>
/// Opens a small pin launcher from tray, or from RegisterHotKey when
/// GET /api/desktop/shell-config launcher.enabled is true. The chord is
/// launcher.hotkey from that payload. Does not write shell-config. Safe mode
/// never constructs this service.
/// </summary>
internal sealed class AppLauncherHotkeyService : IDisposable
{
    private readonly ApiClient _api;
    private readonly PinStore _pins;
    private readonly bool _enabled;
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 15_000 };

    private LauncherHotkey? _hotkey;
    private AppLauncherWindow? _window;
    private bool _configInFlight;
    private bool _openInFlight;
    private bool _disposed;
    private bool _launcherEnabled;

    public AppLauncherHotkeyService(ApiClient api, PinStore pins, bool safeCli, bool shiftHeldAtStart)
    {
        _api = api;
        _pins = pins;
        _enabled = LauncherHotkeyPolicy.MayOffer(safeCli, shiftHeldAtStart);
        if (!_enabled) return;

        try
        {
            _hotkey = new LauncherHotkey(OpenFromHotkey);
        }
        catch (Exception ex)
        {
            AppLog.Error("LauncherHotkey construct", ex);
            _hotkey = null;
        }

        _refreshTimer.Tick += (_, _) => _ = RefreshConfigAsync();
        _refreshTimer.Start();
        _ = RefreshConfigAsync();
    }

    public bool Enabled => _enabled;

    public void OpenFromTray()
    {
        if (!_enabled || _disposed) return;
        _ = OpenAsync();
    }

    private void OpenFromHotkey()
    {
        if (!_enabled || _disposed) return;
        if (!_launcherEnabled) return;
        _ = OpenAsync();
    }

    private async Task RefreshConfigAsync()
    {
        if (!_enabled || _disposed || _configInFlight) return;
        _configInFlight = true;
        try
        {
            var cfg = await _api.GetAsync(LauncherHotkeyPolicy.ShellConfigPath).ConfigureAwait(true);
            var configOk = cfg is { } c && JsonUtil.IsObject(c);
            if (!LauncherHotkeyPolicy.TryReadLauncher(cfg, configOk, out var enabled, out var hotkey))
            {
                // Unreachable or missing launcher: do not invent a chord.
                // Keep a previously registered hotkey only if we already had one.
                if (!_launcherEnabled)
                    ApplyHotkey(enabled: false, hotkey: null);
                return;
            }

            _launcherEnabled = enabled;
            ApplyHotkey(enabled, hotkey);
        }
        catch (Exception ex)
        {
            AppLog.Error("AppLauncher RefreshConfigAsync", ex);
        }
        finally
        {
            _configInFlight = false;
        }
    }

    private void ApplyHotkey(bool enabled, string? hotkey)
    {
        try
        {
            if (!LauncherHotkeyPolicy.MayRegisterHotkey(
                    safeCli: false,
                    shiftHeldAtStart: false,
                    enabled,
                    hotkey)
                || !LauncherHotkeyPolicy.TryParseHotkey(hotkey, out var modifiers, out var vk))
            {
                _hotkey?.Unregister();
                return;
            }

            if (_hotkey == null) return;
            _hotkey.TryRegister(modifiers, vk);
        }
        catch (Exception ex)
        {
            AppLog.Error("AppLauncher ApplyHotkey", ex);
            try { _hotkey?.Unregister(); }
            catch { /* ignore */ }
        }
    }

    private async Task OpenAsync()
    {
        if (!_enabled || _disposed || _openInFlight) return;
        _openInFlight = true;
        try
        {
            var set = await _pins.LoadAsync().ConfigureAwait(true);
            var pins = set?.Pins ?? new List<PinDto>();
            ShowWindow(pins);
        }
        catch (Exception ex)
        {
            AppLog.Error("AppLauncher OpenAsync", ex);
            try
            {
                var cached = _pins.Current?.Pins ?? PinStore.BuiltInDefaults().Pins;
                ShowWindow(cached);
            }
            catch (Exception inner)
            {
                AppLog.Error("AppLauncher OpenAsync cache", inner);
            }
        }
        finally
        {
            _openInFlight = false;
        }
    }

    private void ShowWindow(IReadOnlyList<PinDto> pins)
    {
        Dispatch(() =>
        {
            try
            {
                _window ??= CreateWindow();
                _window.Topmost = false;
                _window.ShowPins(pins);
            }
            catch (Exception ex)
            {
                AppLog.Error("AppLauncher ShowWindow", ex);
            }
        });
    }

    private AppLauncherWindow CreateWindow()
    {
        var window = new AppLauncherWindow();
        System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(window);
        window.PinActivated += pin =>
        {
            try
            {
                if (!AppLauncher.Launch(pin, out var err) && !string.IsNullOrWhiteSpace(err))
                    AppLog.Info($"Launcher pin launch failed: {err}");
            }
            catch (Exception ex)
            {
                AppLog.Error("AppLauncher launch pin", ex);
            }
        };
        return window;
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
            AppLog.Error("AppLauncher Dispatch", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _refreshTimer.Stop();
        try { _hotkey?.Dispose(); }
        catch (Exception ex) { AppLog.Error("launcher hotkey dispose", ex); }
        _hotkey = null;
        Dispatch(() =>
        {
            try { _window?.ForceClose(); }
            catch (Exception ex) { AppLog.Error("AppLauncher ForceClose", ex); }
            _window = null;
        });
    }
}

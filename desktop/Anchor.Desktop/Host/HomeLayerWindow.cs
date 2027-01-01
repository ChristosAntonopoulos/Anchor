using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;
using Anchor.Desktop.Core;
using Anchor.Desktop.Launcher;

namespace Anchor.Desktop.Host;

/// <summary>
/// Borderless opaque home layer: layout grid + pin dock. Never TopMost, never activates.
/// </summary>
internal sealed class HomeLayerWindow : Window
{
    private readonly LayoutService _layouts;
    private readonly WidgetRegistry _registry;
    private readonly DataHub _dataHub;
    private readonly MessageBus _bus;
    private readonly PinStore _pins;
    private readonly QuickAddTaskService? _quickAdd;
    private readonly HabitCheckOffService? _habitCheck;
    private readonly TaskCheckOffService? _taskCheck;
    private readonly ScheduleChecklistCheckOffService? _scheduleChecklist;
    private readonly DesktopAttacher _attacher = new();
    private IDisposable? _quickAddEditSub;
    private bool _quickAddEditing;
    private readonly DockPanel _root = new();
    private readonly Grid _grid = new();
    private readonly List<WidgetHostControl> _hosts = new();
    private readonly PinDockControl _dock;
    private readonly TextBlock _statusBanner = new();
    private HwndSource? _source;
    private CancellationTokenSource? _pollCts;
    private int _layoutPollSec = 60;
    private bool _suspended;
    private bool _forceClose;
    private IntPtr _host = IntPtr.Zero;
    private IntPtr _defView = IntPtr.Zero;
    private bool _bottomMode;
    private DesktopAttacher.MonitorBounds? _monitor;
    private int _verifyFails;
    private int _lastWidgetCount;
    private int _lastPinCount;
    private bool _contentRendered;

    public IntPtr Hwnd { get; private set; }
    public IntPtr AttachedHost => _host;
    public bool IsBottomMode => _bottomMode;
    public IntPtr DefView => _defView;
    public PinDockControl PinDock => _dock;
    public int LastWidgetCount => _lastWidgetCount;
    public int LastPinCount => _lastPinCount;
    public bool ContentHasRendered => _contentRendered;
    public event Action? ExitHomeRequested;
    public event Action? ShownAndRendered;

    public HomeLayerWindow(
        LayoutService layouts,
        WidgetRegistry registry,
        DataHub dataHub,
        MessageBus bus,
        PinStore pins,
        QuickAddTaskService? quickAdd = null,
        HabitCheckOffService? habitCheck = null,
        TaskCheckOffService? taskCheck = null,
        ScheduleChecklistCheckOffService? scheduleChecklist = null)
    {
        _layouts = layouts;
        _registry = registry;
        _dataHub = dataHub;
        _bus = bus;
        _pins = pins;
        _quickAdd = quickAdd;
        _habitCheck = habitCheck;
        _taskCheck = taskCheck;
        _scheduleChecklist = scheduleChecklist;
        _dock = new PinDockControl(pins);

        Title = "Anchor Home";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = false;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x14));
        Focusable = false;
        if (AppIcon.Wpf != null)
            Icon = AppIcon.Wpf;

        _statusBanner.Text = "Loading…";
        _statusBanner.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7));
        _statusBanner.Margin = new Thickness(24, 24, 24, 8);
        _statusBanner.FontSize = 14;
        _statusBanner.Visibility = Visibility.Collapsed;

        var content = new DockPanel();
        DockPanel.SetDock(_dock, System.Windows.Controls.Dock.Bottom);
        content.Children.Add(_dock);

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(24, 24, 24, 8),
            Content = _grid
        };
        DesktopScrollBarChrome.Apply(scroll);
        content.Children.Add(scroll);

        var overlay = new Grid();
        overlay.Children.Add(content);
        overlay.Children.Add(_statusBanner);
        _root.Children.Add(overlay);
        Content = _root;

        _quickAddEditSub = _bus.Subscribe(QuickAddTaskPolicy.EditingTopic, payload =>
        {
            var editing = payload is true;
            void Apply() => SetQuickAddEditing(editing);
            if (Dispatcher.CheckAccess()) Apply();
            else Dispatcher.BeginInvoke(Apply);
        });
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _quickAddEditing)
            {
                _bus.Publish(QuickAddTaskPolicy.DismissTopic);
                e.Handled = true;
            }
        };

        SourceInitialized += OnSourceInitialized;
        ContentRendered += (_, _) =>
        {
            _contentRendered = true;
            try { ShownAndRendered?.Invoke(); }
            catch (Exception ex) { AppLog.Error("HomeLayerWindow.ShownAndRendered", ex); }
        };
        Closing += (_, e) =>
        {
            if (_forceClose) return;
            e.Cancel = true;
            ExitHomeRequested?.Invoke();
        };
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        Hwnd = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(Hwnd);
        _source?.AddHook(WndProc);
        ApplyPopupStyles(Hwnd);
    }

    private static void ApplyPopupStyles(IntPtr hwnd)
    {
        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
        style = NativeMethods.WS_POPUP | NativeMethods.WS_CLIPCHILDREN | NativeMethods.WS_CLIPSIBLINGS | NativeMethods.WS_VISIBLE;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE, (IntPtr)style);
        DesktopAttacher.ApplyNoActivateStyles(hwnd);
        NativeMethods.SetWindowPos(
            hwnd, IntPtr.Zero, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER
            | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_FRAMECHANGED);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            // Quick-add needs the keyboard. Other home clicks still must not steal focus.
            if (_quickAddEditing)
                return IntPtr.Zero;
            handled = true;
            return (IntPtr)NativeMethods.MA_NOACTIVATE;
        }

        if (msg == NativeMethods.WM_WINDOWPOSCHANGING)
        {
            try
            {
                var pos = Marshal.PtrToStructure<NativeMethods.WINDOWPOS>(lParam);
                var changed = false;
                // Never allow Topmost.
                if (pos.hwndInsertAfter == NativeMethods.HWND_TOPMOST)
                {
                    pos.hwndInsertAfter = NativeMethods.HWND_BOTTOM;
                    changed = true;
                }
                // Raised / F1: pin HWND_BOTTOM whenever z-order is being changed.
                if (_bottomMode && (pos.flags & NativeMethods.SWP_NOZORDER) == 0
                    && pos.hwndInsertAfter != NativeMethods.HWND_BOTTOM)
                {
                    pos.hwndInsertAfter = NativeMethods.HWND_BOTTOM;
                    changed = true;
                }
                if (changed)
                    Marshal.StructureToPtr(pos, lParam, false);
            }
            catch { /* ignore */ }
        }

        if (msg == NativeMethods.WM_SYSCOMMAND && ((int)wParam & 0xFFF0) == NativeMethods.SC_MINIMIZE)
        {
            handled = true;
            return IntPtr.Zero;
        }

        return IntPtr.Zero;
    }

    public DesktopAttacher.AttachResult Attach(
        DesktopAttacher.AttachMode mode,
        DesktopAttacher.MonitorBounds monitor)
    {
        _monitor = monitor;
        if (Hwnd == IntPtr.Zero)
            Hwnd = new WindowInteropHelper(this).EnsureHandle();

        var result = _attacher.Attach(Hwnd, mode, out _host);
        RestoreQuickAddFocusIfNeeded();
        // Raised Win11 path is top-level HWND_BOTTOM (same z-order maintenance as F1).
        _bottomMode = result is DesktopAttacher.AttachResult.BottomWindow
                                   or DesktopAttacher.AttachResult.AttachedRaised
                      || mode == DesktopAttacher.AttachMode.Bottom;

        var desk = _attacher.FindDesktopHost();
        _defView = desk?.DefView ?? IntPtr.Zero;

        // Native work-area placement stays in physical pixels so the pin dock sits
        // above the taskbar. WPF Left/Top/Width/Height are DIPs and must not undo it.
        PlaceNativeOnWorkArea(monitor);
        ApplyWpfWorkAreaDips(monitor);

        AppLog.Info(
            $"HomeLayerWindow positioned work=({monitor.WorkX},{monitor.WorkY} {monitor.WorkW}x{monitor.WorkH}) " +
            $"monitor=({monitor.X},{monitor.Y} {monitor.Width}x{monitor.Height}) " +
            $"result={result} bottom={_bottomMode} hwnd=0x{Hwnd.ToInt64():X}");

        return result;
    }

    public bool HealthVerify()
    {
        var ok = _attacher.Verify(Hwnd, _host, _bottomMode, _defView);
        if (!ok)
        {
            _verifyFails++;
            return false;
        }
        _verifyFails = 0;

        // Re-assert bottom when in F1/raised and desktop is foreground.
        if (_bottomMode && _monitor != null)
        {
            _attacher.PlaceBottom(Hwnd);
            NativeMethods.SetWindowPos(
                Hwnd, NativeMethods.HWND_BOTTOM,
                _monitor.WorkX, _monitor.WorkY, _monitor.WorkW, _monitor.WorkH,
                NativeMethods.SWP_NOACTIVATE);
        }

        return true;
    }

    public int VerifyFailCount => _verifyFails;

    public void Reposition(DesktopAttacher.MonitorBounds monitor)
    {
        _monitor = monitor;
        PlaceNativeOnWorkArea(monitor);
        ApplyWpfWorkAreaDips(monitor);
    }

    private void PlaceNativeOnWorkArea(DesktopAttacher.MonitorBounds monitor)
    {
        if (_bottomMode)
        {
            NativeMethods.SetWindowPos(
                Hwnd, NativeMethods.HWND_BOTTOM,
                monitor.WorkX, monitor.WorkY, monitor.WorkW, monitor.WorkH,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            return;
        }

        _attacher.PositionOnWorkArea(Hwnd, _host, monitor);
    }

    private void ApplyWpfWorkAreaDips(DesktopAttacher.MonitorBounds monitor)
    {
        var (scaleX, scaleY) = WindowDpiScale();
        var dip = MonitorDip.WorkAreaToDip(
            monitor.WorkX, monitor.WorkY, monitor.WorkW, monitor.WorkH, scaleX, scaleY);
        Left = dip.Left;
        Top = dip.Top;
        Width = dip.Width;
        Height = dip.Height;
    }

    private (double ScaleX, double ScaleY) WindowDpiScale()
    {
        try
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            if (dpi.DpiScaleX > 0 && dpi.DpiScaleY > 0)
                return (dpi.DpiScaleX, dpi.DpiScaleY);
        }
        catch { /* fall through */ }

        try
        {
            var target = _source?.CompositionTarget;
            if (target != null)
            {
                var m = target.TransformToDevice;
                if (m.M11 > 0 && m.M22 > 0)
                    return (m.M11, m.M22);
            }
        }
        catch { /* fall through */ }

        return (MonitorDip.DefaultScale, MonitorDip.DefaultScale);
    }

    public async Task BootstrapAsync(int layoutPollSec, bool dockEnabled, bool dockOnly = false, CancellationToken ct = default)
    {
        _layoutPollSec = Math.Max(15, layoutPollSec);
        _dock.SetEnabled(dockEnabled);
        ShowStatus("Loading layout…");
        try
        {
            if (!dockOnly)
            {
                var layout = await _layouts.LoadAsync(ct).ConfigureAwait(true);
                await ApplyLayoutAsync(layout, ct).ConfigureAwait(true);
            }
            var pins = await _pins.LoadAsync(ct).ConfigureAwait(true);
            _dock.Render(pins);
            _lastPinCount = pins.Pins.Count;
            ClearStatus();
            AppLog.Info(
                $"home shown widgets={_lastWidgetCount} pins={_lastPinCount} " +
                $"hwnd=0x{Hwnd.ToInt64():X} bottom={_bottomMode} " +
                $"work={(_monitor == null ? "?" : $"{_monitor.WorkX},{_monitor.WorkY} {_monitor.WorkW}x{_monitor.WorkH}")}");
            // Force a render pass so ContentRendered / crash-guard clear can fire promptly.
            try
            {
                Dispatcher.Invoke(DispatcherPriority.Loaded, () => { });
                Dispatcher.Invoke(DispatcherPriority.Render, () => { });
            }
            catch { /* ignore */ }
            _contentRendered = true;
            try { ShownAndRendered?.Invoke(); }
            catch (Exception ex) { AppLog.Error("HomeLayerWindow.ShownAndRendered", ex); }
        }
        catch (Exception ex)
        {
            AppLog.Error("HomeLayerWindow.BootstrapAsync", ex);
            ShowStatus($"Home failed: {ex.Message}");
            throw;
        }

        if (!dockOnly)
            StartPoll();
    }

    private void StartPoll()
    {
        _pollCts?.Cancel();
        _pollCts = new CancellationTokenSource();
        var ct = _pollCts.Token;
        _ = _layouts.StartPollingAsync(_layoutPollSec, async l =>
        {
            await Dispatcher.InvokeAsync(async () =>
            {
                try { await ApplyLayoutAsync(l); }
                catch (Exception ex) { AppLog.Error("home layout poll", ex); }
            });
        }, ct);
        _ = _pins.StartPollingAsync(_layoutPollSec, async p =>
        {
            await Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    _dock.Render(p);
                    _lastPinCount = p.Pins.Count;
                }
                catch (Exception ex) { AppLog.Error("home pins poll", ex); }
            });
        }, ct);
    }

    private async Task ApplyLayoutAsync(JsonElement layout, CancellationToken ct = default)
    {
        foreach (var h in _hosts)
            await h.DisposeWidgetAsync().ConfigureAwait(true);
        _hosts.Clear();
        _grid.Children.Clear();
        _grid.RowDefinitions.Clear();
        _grid.ColumnDefinitions.Clear();

        var columns = 12;
        var rowHeight = 120.0;
        var gap = 12.0;
        if (JsonUtil.TryObject(layout, "grid", out var grid))
        {
            if (JsonUtil.TryInt(grid, "columns", out var c)) columns = Math.Max(1, c);
            if (JsonUtil.TryInt(grid, "rowHeight", out var rh)) rowHeight = Math.Max(40, rh);
            if (JsonUtil.TryInt(grid, "gap", out var g)) gap = Math.Max(0, g);
        }

        // Responsive row height for home: fit work area above dock, in DIPs.
        if (_monitor != null)
        {
            var (_, scaleY) = WindowDpiScale();
            rowHeight = MonitorDip.ResponsiveRowHeight(_monitor.WorkH, scaleY);
        }

        if (JsonUtil.TryObject(layout, "theme", out var theme))
        {
            var bg = JsonUtil.TryString(theme, "background");
            if (!string.IsNullOrWhiteSpace(bg))
            {
                try { Background = (SolidColorBrush)new BrushConverter().ConvertFromString(bg!)!; }
                catch { /* keep */ }
            }
        }

        var schemaOk = !JsonUtil.TryInt(layout, "schemaVersion", out var schema) || schema <= 2;
        for (var i = 0; i < columns; i++)
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var maxRow = 0;
        var placements = new List<(int X, int Y, int W, int H, string Id, string Type, JsonElement Settings, bool Visible)>();
        if (schemaOk && JsonUtil.TryArray(layout, "widgets", out var widgets))
        {
            foreach (var w in widgets.EnumerateArray())
            {
                if (!JsonUtil.IsObject(w)) continue;
                var visible = !JsonUtil.TryBool(w, "visible", out var v) || v;
                var id = JsonUtil.TryString(w, "instanceId") ?? Guid.NewGuid().ToString("N");
                var type = JsonUtil.TryString(w, "type") ?? "unknown";
                var x = JsonUtil.TryInt(w, "x", out var xv) ? xv : 0;
                var y = JsonUtil.TryInt(w, "y", out var yv) ? yv : 0;
                var ww = JsonUtil.TryInt(w, "w", out var wv) ? Math.Max(1, wv) : 2;
                var hh = JsonUtil.TryInt(w, "h", out var hv) ? Math.Max(1, hv) : 2;
                JsonElement settings = default;
                if (JsonUtil.TryObject(w, "settings", out var s)) settings = s.Clone();
                placements.Add((x, y, ww, hh, id, type, settings, visible));
                maxRow = Math.Max(maxRow, y + hh);
            }
        }

        for (var r = 0; r < Math.Max(1, maxRow); r++)
            _grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(rowHeight) });

        foreach (var p in placements.Where(p => p.Visible))
        {
            var host = new WidgetHostControl(_registry, _dataHub, _bus, _quickAdd, _habitCheck, _taskCheck, _scheduleChecklist)
            {
                Margin = new Thickness(gap / 2)
            };
            Grid.SetColumn(host, Math.Clamp(p.X, 0, columns - 1));
            Grid.SetRow(host, Math.Max(0, p.Y));
            Grid.SetColumnSpan(host, Math.Clamp(p.W, 1, columns - Math.Clamp(p.X, 0, columns - 1)));
            Grid.SetRowSpan(host, Math.Max(1, p.H));
            _grid.Children.Add(host);
            _hosts.Add(host);
            await host.BindAsync(p.Id, p.Type, p.Settings, ct).ConfigureAwait(true);
        }

        _lastWidgetCount = _hosts.Count;
    }

    public void Suspend()
    {
        if (_suspended) return;
        _suspended = true;
        foreach (var h in _hosts) h.Suspend();
        _dataHub.Suspend();
        _pollCts?.Cancel();
        _pollCts = null;
    }

    public void Resume()
    {
        if (!_suspended) return;
        _suspended = false;
        _dataHub.Resume();
        foreach (var h in _hosts) h.Resume();
        StartPoll();
    }

    public void ForceClose()
    {
        _forceClose = true;
        _pollCts?.Cancel();
        try { _attacher.Detach(Hwnd); } catch { /* ignore */ }
        try { _source?.RemoveHook(WndProc); } catch { /* ignore */ }
        Close();
    }

    private void ShowStatus(string msg)
    {
        _statusBanner.Text = msg;
        _statusBanner.Visibility = Visibility.Visible;
    }

    private void ClearStatus() => _statusBanner.Visibility = Visibility.Collapsed;

    private void SetQuickAddEditing(bool editing)
    {
        _quickAddEditing = editing;
        if (Hwnd == IntPtr.Zero) return;

        if (editing)
        {
            Focusable = true;
            ShowActivated = true;
            var ex = NativeMethods.GetWindowLongPtr(Hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            ex &= ~NativeMethods.WS_EX_NOACTIVATE;
            ex &= ~NativeMethods.WS_EX_TOPMOST;
            NativeMethods.SetWindowLongPtr(Hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)ex);
            Topmost = false;
            Activate();
            // Stay at the desktop bottom; never rise over other windows.
            if (_bottomMode)
                NativeMethods.SetWindowPos(
                    Hwnd, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE);
            return;
        }

        Focusable = false;
        ShowActivated = false;
        DesktopAttacher.ApplyNoActivateStyles(Hwnd);
        Topmost = false;
        if (_bottomMode && _monitor != null)
            PlaceNativeOnWorkArea(_monitor);
    }

    private void RestoreQuickAddFocusIfNeeded()
    {
        if (_quickAddEditing)
            SetQuickAddEditing(true);
    }

    protected override void OnClosed(EventArgs e)
    {
        _pollCts?.Cancel();
        try { _quickAddEditSub?.Dispose(); } catch { /* ignore */ }
        _quickAddEditSub = null;
        base.OnClosed(e);
    }
}

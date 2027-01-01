using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using Brushes = System.Windows.Media.Brushes;
using Cursors = System.Windows.Input.Cursors;
using Anchor.Desktop.Core;

namespace Anchor.Desktop.Host;

internal sealed class ShellWindow : Window
{
    private readonly LayoutService _layouts;
    private readonly WidgetRegistry _registry;
    private readonly DataHub _dataHub;
    private readonly MessageBus _bus;
    private readonly QuickAddTaskService? _quickAdd;
    private readonly HabitCheckOffService? _habitCheck;
    private readonly TaskCheckOffService? _taskCheck;
    private readonly ScheduleChecklistCheckOffService? _scheduleChecklist;
    private IDisposable? _quickAddEditSub;
    private bool _quickAddEditing;
    private readonly DockPanel _root = new();
    private readonly Grid _grid = new();
    private readonly TextBlock _statusBanner = new();
    private readonly List<WidgetHostControl> _hosts = new();
    private CancellationTokenSource? _pollCts;
    private int _layoutPollSec = 60;
    private bool _suspended;
    private bool _contentRendered;
    private readonly DispatcherTimer _watchdog = new() { Interval = TimeSpan.FromSeconds(10) };
    private bool _kioskEnabled;

    public event Action? CloseToTrayRequested;
    private bool _forceClose;

    public ShellWindow(
        LayoutService layouts,
        WidgetRegistry registry,
        DataHub dataHub,
        MessageBus bus,
        QuickAddTaskService? quickAdd = null,
        HabitCheckOffService? habitCheck = null,
        TaskCheckOffService? taskCheck = null,
        ScheduleChecklistCheckOffService? scheduleChecklist = null)
    {
        _layouts = layouts;
        _registry = registry;
        _dataHub = dataHub;
        _bus = bus;
        _quickAdd = quickAdd;
        _habitCheck = habitCheck;
        _taskCheck = taskCheck;
        _scheduleChecklist = scheduleChecklist;

        Title = "Anchor";
        // Default: normal resizable non-Topmost window — never fullscreen/kiosk unless configured.
        ApplyNormalChrome();
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x14));
        ShowInTaskbar = true;
        if (AppIcon.Wpf != null)
            Icon = AppIcon.Wpf;

        var titleBar = new DockPanel { Height = 36, LastChildFill = true };
        var closeBtn = new Button
        {
            Content = "×",
            Width = 44,
            FontSize = 18,
            Cursor = Cursors.Hand,
            ToolTip = "Hide to tray (Esc)"
        };
        DesktopButtonChrome.Apply(closeBtn);
        closeBtn.Click += (_, _) => HideToTray();
        DockPanel.SetDock(closeBtn, Dock.Right);
        titleBar.Children.Add(closeBtn);
        titleBar.Children.Add(new TextBlock
        {
            Text = "Anchor",
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
            FontSize = 14
        });

        _statusBanner.Text = "Loading layout…";
        _statusBanner.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7));
        _statusBanner.Margin = new Thickness(16);
        _statusBanner.FontSize = 14;
        _statusBanner.TextWrapping = TextWrapping.Wrap;
        _statusBanner.Visibility = Visibility.Visible;

        var body = new Grid();
        body.Children.Add(_grid);
        body.Children.Add(_statusBanner);

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = body
        };
        DesktopScrollBarChrome.Apply(scroll);
        DockPanel.SetDock(titleBar, Dock.Top);
        _root.Children.Add(titleBar);
        _root.Children.Add(scroll);
        Content = _root;

        _quickAddEditSub = _bus.Subscribe(QuickAddTaskPolicy.EditingTopic, payload =>
        {
            _quickAddEditing = payload is true;
        });
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                if (_quickAddEditing)
                {
                    _bus.Publish(QuickAddTaskPolicy.DismissTopic);
                    e.Handled = true;
                    return;
                }

                HideToTray();
                e.Handled = true;
            }
        };

        Closing += (_, e) =>
        {
            if (_forceClose) return;
            e.Cancel = true;
            HideToTray();
        };

        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized)
            {
                Suspend();
            }
            else if (IsVisible)
            {
                Resume();
            }
        };

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Resume();
                StartWatchdog();
            }
            else
            {
                Suspend();
                _watchdog.Stop();
            }
        };

        DesktopTitleBarChrome.Attach(this);

        _watchdog.Tick += (_, _) =>
        {
            _watchdog.Stop();
            if (_contentRendered) return;
            AppLog.Error("ShellWindow watchdog: no content rendered in 10s — dropping kiosk/Topmost and showing error");
            ApplyNormalChrome();
            ShowError("Shell did not render content in time. Check API connectivity, then use tray → Show Anchor.");
        };
    }

    /// <summary>Apply shell-config flags. Fullscreen/kiosk only when explicitly enabled.</summary>
    public void ApplyShellConfig(bool fullscreenKiosk)
    {
        _kioskEnabled = fullscreenKiosk;
        if (_kioskEnabled)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            Topmost = false; // never Topmost even in kiosk — CAD/Task Manager stay reachable
        }
        else
        {
            ApplyNormalChrome();
        }
    }

    private void ApplyNormalChrome()
    {
        WindowStyle = WindowStyle.SingleBorderWindow;
        ResizeMode = ResizeMode.CanResize;
        WindowState = WindowState.Normal;
        Width = Math.Max(Width, 1100);
        Height = Math.Max(Height, 720);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = false;
        _kioskEnabled = false;
    }

    private void StartWatchdog()
    {
        _contentRendered = false;
        _watchdog.Stop();
        _watchdog.Interval = TimeSpan.FromSeconds(10);
        _watchdog.Start();
    }

    private void ShowError(string reason)
    {
        _statusBanner.Text = string.IsNullOrWhiteSpace(reason) ? "Shell error." : reason;
        _statusBanner.Foreground = new SolidColorBrush(Color.FromRgb(0xF0, 0xB0, 0x80));
        _statusBanner.Visibility = Visibility.Visible;
    }

    private void ShowLoading(string message)
    {
        _statusBanner.Text = message;
        _statusBanner.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7));
        _statusBanner.Visibility = Visibility.Visible;
    }

    private void ClearBanner()
    {
        _statusBanner.Visibility = Visibility.Collapsed;
    }

    public void HideToTray()
    {
        Hide();
        Suspend();
        CloseToTrayRequested?.Invoke();
    }

    public async Task BootstrapAsync(int layoutPollSec, CancellationToken ct = default)
    {
        _layoutPollSec = Math.Max(15, layoutPollSec);
        ShowLoading("Loading layout…");
        StartWatchdog();
        try
        {
            var layout = await _layouts.LoadAsync(ct).ConfigureAwait(true);
            await ApplyLayoutAsync(layout, ct).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Error("ShellWindow.BootstrapAsync", ex);
            ApplyNormalChrome();
            ShowError($"Layout failed: {ex.Message}");
            throw;
        }

        if (IsVisible)
            StartLayoutPoll();
    }

    private void StartLayoutPoll()
    {
        if (_pollCts != null && !_pollCts.IsCancellationRequested) return;
        _pollCts?.Cancel();
        _pollCts = new CancellationTokenSource();
        _ = _layouts.StartPollingAsync(_layoutPollSec, async l =>
        {
            await Dispatcher.InvokeAsync(async () =>
            {
                try { await ApplyLayoutAsync(l); }
                catch (Exception ex)
                {
                    AppLog.Error("apply layout poll", ex);
                    ShowError($"Layout refresh failed: {ex.Message}");
                }
            });
        }, _pollCts.Token);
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
        StartLayoutPoll();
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

        if (JsonUtil.TryObject(layout, "theme", out var theme))
        {
            var bg = JsonUtil.TryString(theme, "background");
            if (!string.IsNullOrWhiteSpace(bg))
            {
                try { Background = (SolidColorBrush)new BrushConverter().ConvertFromString(bg!)!; }
                catch { /* keep default */ }
            }
        }

        var schemaOk = !JsonUtil.TryInt(layout, "schemaVersion", out var schema) || schema <= 1;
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
        else
        {
            placements.Add((0, 0, columns, 1, "unsupported", "unsupported", default, true));
            maxRow = 1;
        }

        for (var r = 0; r < Math.Max(1, maxRow); r++)
            _grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(rowHeight) });

        var bound = 0;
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
            if (!schemaOk || p.Type == "unsupported")
                await host.BindAsync(p.Id, "unsupported_schema", p.Settings, ct).ConfigureAwait(true);
            else
                await host.BindAsync(p.Id, p.Type, p.Settings, ct).ConfigureAwait(true);
            bound++;
        }

        if (bound == 0)
        {
            ShowError("Layout loaded but no visible widgets.");
            _contentRendered = true;
            _watchdog.Stop();
            return;
        }

        ClearBanner();
        _contentRendered = true;
        _watchdog.Stop();
    }

    public void ForceClose()
    {
        _forceClose = true;
        _pollCts?.Cancel();
        _watchdog.Stop();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        _pollCts?.Cancel();
        _watchdog.Stop();
        try { _quickAddEditSub?.Dispose(); } catch { /* ignore */ }
        _quickAddEditSub = null;
        base.OnClosed(e);
    }
}

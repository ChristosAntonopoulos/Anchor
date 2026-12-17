using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Anchor.Desktop.Core;

namespace Anchor.Desktop.Host;

internal sealed class ShellWindow : Window
{
    private readonly LayoutService _layouts;
    private readonly WidgetRegistry _registry;
    private readonly DataHub _dataHub;
    private readonly MessageBus _bus;
    private readonly Grid _grid = new();
    private readonly List<WidgetHostControl> _hosts = new();
    private CancellationTokenSource? _pollCts;
    private int _layoutPollSec = 60;
    private bool _suspended;

    public event Action? CloseToTrayRequested;
    private bool _forceClose;

    public ShellWindow(LayoutService layouts, WidgetRegistry registry, DataHub dataHub, MessageBus bus)
    {
        _layouts = layouts;
        _registry = registry;
        _dataHub = dataHub;
        _bus = bus;

        Title = "Anchor";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x14));
        ShowInTaskbar = true;
        Content = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _grid
        };

        Closing += (_, e) =>
        {
            if (_forceClose) return;
            e.Cancel = true;
            Hide();
            Suspend();
            CloseToTrayRequested?.Invoke();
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
            if (IsVisible) Resume();
            else Suspend();
        };
    }

    public async Task BootstrapAsync(int layoutPollSec, CancellationToken ct = default)
    {
        _layoutPollSec = Math.Max(15, layoutPollSec);
        var layout = await _layouts.LoadAsync(ct).ConfigureAwait(true);
        await ApplyLayoutAsync(layout, ct).ConfigureAwait(true);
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
                catch (Exception ex) { AppLog.Error("apply layout poll", ex); }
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

        foreach (var p in placements.Where(p => p.Visible))
        {
            var host = new WidgetHostControl(_registry, _dataHub, _bus)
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
        }
    }

    public void ForceClose()
    {
        _forceClose = true;
        _pollCts?.Cancel();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        _pollCts?.Cancel();
        base.OnClosed(e);
    }
}

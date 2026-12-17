using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Orientation = System.Windows.Controls.Orientation;
using Anchor.Desktop.Sdk;

namespace Anchor.Desktop.Widgets;

internal sealed class TodayTop3Widget : IWidget
{
    private IWidgetContext? _ctx;
    private StackPanel? _list;
    private TextBlock? _status;
    private IDisposable? _sub;

    public WidgetManifest Manifest { get; } = new(
        "today_top3", "Today top 3", "1.0.0", (6, 3), (3, 2),
        new[] { "/api/Tasks/today" }, 120);

    public Task<FrameworkElement> InitializeAsync(IWidgetContext context, CancellationToken ct = default)
    {
        _ctx = context;
        var root = new DockPanel { Margin = new Thickness(16) };
        var title = new TextBlock
        {
            Text = "Today",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            Margin = new Thickness(0, 0, 0, 12)
        };
        DockPanel.SetDock(title, Dock.Top);
        root.Children.Add(title);

        _status = new TextBlock
        {
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            Visibility = Visibility.Collapsed
        };
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(_status);

        _list = new StackPanel();
        root.Children.Add(_list);

        _sub = context.DataHub.Subscribe("/api/Tasks/today", Manifest.DefaultRefreshSec ?? 120, OnData);
        return Task.FromResult<FrameworkElement>(root);
    }

    private void OnData(JsonElement? data, bool offline)
    {
        var list = _list;
        var status = _status;
        if (list == null) return;

        void Apply()
        {
            list.Children.Clear();
            if (status != null)
            {
                status.Visibility = offline ? Visibility.Visible : Visibility.Collapsed;
                status.Text = offline ? "offline" : string.Empty;
            }

            if (data == null)
            {
                list.Children.Add(Muted("No tasks"));
                return;
            }

            var items = new List<(string Title, int Rank, bool Done)>();
            if (data.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in data.Value.EnumerateArray())
                    TryAdd(el, items);
            }
            else if (JsonUtil.IsObject(data.Value) && JsonUtil.TryArray(data.Value, "items", out var arr))
            {
                foreach (var el in arr.EnumerateArray())
                    TryAdd(el, items);
            }

            foreach (var item in items.OrderBy(i => i.Rank).Take(3))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
                var mark = new TextBlock
                {
                    Text = item.Done ? "✓" : "○",
                    Width = 22,
                    FontSize = 16,
                    Foreground = new SolidColorBrush(item.Done
                        ? Color.FromRgb(0x6B, 0xCB, 0x8B)
                        : Color.FromRgb(0x8B, 0x98, 0xA8))
                };
                var title = new TextBlock
                {
                    Text = item.Title,
                    FontSize = 18,
                    TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
                    TextWrapping = TextWrapping.Wrap
                };
                row.Children.Add(mark);
                row.Children.Add(title);
                list.Children.Add(row);
            }

            if (items.Count == 0)
                list.Children.Add(Muted("No focus tasks"));
        }

        if (list.Dispatcher.CheckAccess()) Apply();
        else list.Dispatcher.Invoke(Apply);
    }

    private static void TryAdd(JsonElement el, List<(string Title, int Rank, bool Done)> items)
    {
        if (!JsonUtil.IsObject(el)) return;
        var title = JsonUtil.TryString(el, "title") ?? "Untitled";
        var rank = JsonUtil.TryInt(el, "focusRank", out var fr) ? fr : 99;
        var done = JsonUtil.TryBool(el, "completed", out var c) && c;
        items.Add((title, rank, done));
    }

    private static TextBlock Muted(string text) => new()
    {
        Text = text,
        FontSize = 14,
        Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8))
    };

    public void OnResume() { }
    public void OnSuspend() { }

    public ValueTask DisposeAsync()
    {
        _sub?.Dispose();
        _sub = null;
        return ValueTask.CompletedTask;
    }
}

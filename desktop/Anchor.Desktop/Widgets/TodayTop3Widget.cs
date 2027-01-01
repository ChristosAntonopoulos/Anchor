using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using Button = System.Windows.Controls.Button;
using Cursors = System.Windows.Input.Cursors;
using Anchor.Desktop.Core;
using Anchor.Desktop.Host;
using Anchor.Desktop.Sdk;

namespace Anchor.Desktop.Widgets;

internal sealed class TodayTop3Widget : IWidget
{
    private IWidgetContext? _ctx;
    private StackPanel? _list;
    private TextBlock? _status;
    private QuickAddTaskPanel? _quickAdd;
    private IDisposable? _sub;
    private IDisposable? _openSub;
    private IDisposable? _dismissSub;
    private bool _received;

    public WidgetManifest Manifest { get; } = new(
        "today_top3", "Today top 3", "1.0.0", (6, 3), (3, 2),
        new[] { "/api/Tasks/today" }, 120);

    public Task<FrameworkElement> InitializeAsync(IWidgetContext context, CancellationToken ct = default)
    {
        _ctx = context;
        var root = new DockPanel { Margin = new Thickness(16) };
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 12)
        };
        var cal = UiGlyphs.Icon(UiGlyphs.Calendar, 14, new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)));
        if (!UiGlyphs.HasGlyphFont())
            cal.Text = "▣";
        titleRow.Children.Add(cal);
        titleRow.Children.Add(new TextBlock
        {
            Text = "  Today",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            VerticalAlignment = VerticalAlignment.Center
        });
        var addBtn = new Button
        {
            Content = "+ Add",
            Margin = new Thickness(12, 0, 0, 0),
            Padding = new Thickness(8, 2, 8, 2),
            FontSize = 12,
            Cursor = Cursors.Hand,
            Background = new SolidColorBrush(Color.FromRgb(0x15, 0x1B, 0x24)),
            Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x27, 0x33)),
            ToolTip = "Quick add task",
            VerticalAlignment = VerticalAlignment.Center
        };
        DesktopButtonChrome.Apply(addBtn);
        addBtn.Click += (_, _) => OpenQuickAdd();
        titleRow.Children.Add(addBtn);
        DockPanel.SetDock(titleRow, Dock.Top);
        root.Children.Add(titleRow);

        _quickAdd = new QuickAddTaskPanel(context.QuickAdd);
        _quickAdd.Dismissed += () => context.Bus.Publish(QuickAddTaskPolicy.EditingTopic, false);
        DockPanel.SetDock(_quickAdd, Dock.Bottom);
        root.Children.Add(_quickAdd);
        _openSub = context.Bus.Subscribe(QuickAddTaskPolicy.OpenTopic, _ =>
        {
            var panel = _quickAdd;
            if (panel == null) return;
            void Open() => OpenQuickAdd();
            if (panel.Dispatcher.CheckAccess()) Open();
            else panel.Dispatcher.Invoke(Open);
        });
        _dismissSub = context.Bus.Subscribe(QuickAddTaskPolicy.DismissTopic, _ =>
        {
            var panel = _quickAdd;
            if (panel == null) return;
            void Close() => TryDismissQuickAdd();
            if (panel.Dispatcher.CheckAccess()) Close();
            else panel.Dispatcher.Invoke(Close);
        });

        _status = new TextBlock
        {
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            Visibility = Visibility.Collapsed
        };
        DockPanel.SetDock(_status, Dock.Bottom);
        root.Children.Add(_status);

        _list = new StackPanel();
        _list.Children.Add(Muted(WidgetPlaceholder.Loading));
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
                if (offline)
                {
                    status.FontFamily = UiGlyphs.HasGlyphFont()
                        ? new FontFamily($"Segoe UI, {UiGlyphs.FontFluent}, {UiGlyphs.FontMdl2}")
                        : status.FontFamily;
                    status.Text = UiGlyphs.Label(UiGlyphs.CloudOffline, "offline", "!");
                }
                else
                {
                    status.Text = string.Empty;
                }
            }

            _received = true;
            var items = new List<(string Title, int Rank, bool Done)>();
            if (data != null)
            {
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
            }

            var emptyCopy = data == null ? "No tasks" : "No focus tasks";
            var placeholder = WidgetPlaceholder.ForBody(
                _received, data != null, offline, items.Count == 0, emptyCopy);
            if (placeholder != null)
            {
                list.Children.Add(Muted(placeholder));
                return;
            }

            foreach (var item in items.OrderBy(i => i.Rank).Take(3))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
                var mark = UiGlyphs.Icon(
                    item.Done ? UiGlyphs.CheckMark : UiGlyphs.CircleRing,
                    16,
                    new SolidColorBrush(item.Done
                        ? Color.FromRgb(0x6B, 0xCB, 0x8B)
                        : Color.FromRgb(0x8B, 0x98, 0xA8)));
                mark.Width = 22;
                if (!UiGlyphs.HasGlyphFont())
                    mark.Text = item.Done ? "✓" : "○";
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

    private void OpenQuickAdd()
    {
        if (_quickAdd == null || _ctx == null) return;
        _ctx.Bus.Publish(QuickAddTaskPolicy.EditingTopic, true);
        _quickAdd.Open();
    }

    public bool TryDismissQuickAdd()
    {
        if (_quickAdd == null || !_quickAdd.IsOpen) return false;
        _quickAdd.Dismiss();
        return true;
    }

    public void OnResume() { }
    public void OnSuspend() { }

    public ValueTask DisposeAsync()
    {
        _sub?.Dispose();
        _sub = null;
        _openSub?.Dispose();
        _openSub = null;
        _dismissSub?.Dispose();
        _dismissSub = null;
        try { _quickAdd?.Dismiss(); } catch { /* ignore */ }
        _quickAdd = null;
        return ValueTask.CompletedTask;
    }
}

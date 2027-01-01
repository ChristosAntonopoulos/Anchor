using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using Brushes = System.Windows.Media.Brushes;
using Anchor.Desktop.Core;
using Anchor.Desktop.Sdk;

namespace Anchor.Desktop.Widgets;

internal sealed class TodayScheduleWidget : IWidget
{
    private StackPanel? _list;
    private TextBlock? _status;
    private IDisposable? _scheduleSub;
    private IDisposable? _todaySub;
    private JsonElement? _schedule;
    private JsonElement? _today;
    private bool _scheduleOffline;
    private bool _scheduleReceived;

    public WidgetManifest Manifest { get; } = new(
        LayoutWidgetEnsure.TodayScheduleType, "Today's schedule", "1.0.0", (10, 4), (4, 2),
        new[] { "/api/schedule", "/api/today" }, 60);

    public Task<FrameworkElement> InitializeAsync(IWidgetContext context, CancellationToken ct = default)
    {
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
            Text = "  Today's schedule",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            VerticalAlignment = VerticalAlignment.Center
        });
        DockPanel.SetDock(titleRow, Dock.Top);
        root.Children.Add(titleRow);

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
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _list
        };
        DesktopScrollBarChrome.Apply(scroll);
        root.Children.Add(scroll);

        var refresh = Manifest.DefaultRefreshSec ?? 60;
        _scheduleSub = context.DataHub.Subscribe("/api/schedule", refresh, OnSchedule);
        _todaySub = context.DataHub.Subscribe("/api/today", refresh, OnToday);
        return Task.FromResult<FrameworkElement>(root);
    }

    private void OnSchedule(JsonElement? data, bool offline)
    {
        _schedule = data;
        _scheduleOffline = offline;
        _scheduleReceived = true;
        Render();
    }

    private void OnToday(JsonElement? data, bool offline)
    {
        _today = data;
        _ = offline;
        Render();
    }

    private void Render()
    {
        var list = _list;
        var status = _status;
        if (list == null) return;

        void Apply()
        {
            list.Children.Clear();
            var offline = _scheduleOffline;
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

            var blocks = TodayScheduleParser.ParseSchedule(_schedule);
            var current = TodayScheduleParser.ParseCurrentBlock(_today);
            var emptyCopy = _schedule == null ? "No schedule" : "No schedule blocks";
            var placeholder = WidgetPlaceholder.ForBody(
                _scheduleReceived, _schedule != null, offline, blocks.Count == 0, emptyCopy);
            if (placeholder != null)
            {
                list.Children.Add(Muted(placeholder));
                return;
            }

            foreach (var block in blocks)
            {
                var isCurrent = TodayScheduleParser.IsCurrent(block, current);
                list.Children.Add(Row(block, isCurrent));
            }
        }

        if (list.Dispatcher.CheckAccess()) Apply();
        else list.Dispatcher.Invoke(Apply);
    }

    private static Border Row(TodayScheduleParser.Block block, bool isCurrent)
    {
        var range = TodayScheduleParser.FormatRange(block.StartTime, block.EndTime);
        var titleColor = block.Skipped
            ? Color.FromRgb(0x8B, 0x98, 0xA8)
            : Color.FromRgb(0xE8, 0xEE, 0xF7);
        var timeColor = isCurrent
            ? Color.FromRgb(0x6B, 0xCB, 0x8B)
            : Color.FromRgb(0x8B, 0x98, 0xA8);

        var body = new StackPanel { Orientation = Orientation.Horizontal };
        if (!string.IsNullOrEmpty(range))
        {
            body.Children.Add(new TextBlock
            {
                Text = range,
                FontSize = 14,
                FontWeight = isCurrent ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = new SolidColorBrush(timeColor),
                Width = 108,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        var title = new TextBlock
        {
            Text = block.Skipped ? $"{block.Title} (skipped)" : block.Title,
            FontSize = isCurrent ? 18 : 16,
            FontWeight = isCurrent ? FontWeights.SemiBold : FontWeights.Normal,
            TextDecorations = block.Skipped ? TextDecorations.Strikethrough : null,
            Foreground = new SolidColorBrush(isCurrent ? Color.FromRgb(0xE8, 0xEE, 0xF7) : titleColor),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        body.Children.Add(title);

        if (isCurrent)
        {
            body.Children.Add(new TextBlock
            {
                Text = "Now",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0xCB, 0x8B)),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        return new Border
        {
            Background = isCurrent
                ? new SolidColorBrush(Color.FromRgb(0x1C, 0x2A, 0x24))
                : Brushes.Transparent,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(isCurrent ? 8 : 0, 6, 8, 6),
            Margin = new Thickness(0, 0, 0, 6),
            Child = body,
            BorderBrush = isCurrent
                ? new SolidColorBrush(Color.FromRgb(0x6B, 0xCB, 0x8B))
                : Brushes.Transparent,
            BorderThickness = isCurrent ? new Thickness(2, 0, 0, 0) : new Thickness(0)
        };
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
        _scheduleSub?.Dispose();
        _todaySub?.Dispose();
        _scheduleSub = null;
        _todaySub = null;
        return ValueTask.CompletedTask;
    }
}

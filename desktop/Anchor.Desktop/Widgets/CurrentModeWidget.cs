using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using Anchor.Desktop.Core;
using Anchor.Desktop.Sdk;

namespace Anchor.Desktop.Widgets;

/// <summary>Read-only current schedule mode. No check-off, timer, or launcher.</summary>
internal sealed class CurrentModeWidget : IWidget
{
    private StackPanel? _body;
    private TextBlock? _status;
    private IDisposable? _todaySub;
    private IDisposable? _scheduleSub;
    private JsonElement? _today;
    private JsonElement? _schedule;
    private bool _todayOffline;
    private bool _todayReceived;
    private IWidgetContext? _ctx;

    public WidgetManifest Manifest { get; } = new(
        LayoutWidgetEnsure.CurrentModeType, "Current mode", "1.0.0", (10, 4), (4, 2),
        new[] { "/api/today", "/api/schedule" }, 60);

    public Task<FrameworkElement> InitializeAsync(IWidgetContext context, CancellationToken ct = default)
    {
        _ctx = context;
        var root = new DockPanel { Margin = new Thickness(16) };
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 12)
        };
        var mark = UiGlyphs.Icon(UiGlyphs.Play, 14, new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)));
        if (!UiGlyphs.HasGlyphFont())
            mark.Text = "▶";
        titleRow.Children.Add(mark);
        titleRow.Children.Add(new TextBlock
        {
            Text = "  Current mode",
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

        _body = new StackPanel();
        _body.Children.Add(Muted(WidgetPlaceholder.Loading));
        root.Children.Add(_body);

        var refresh = Manifest.DefaultRefreshSec ?? 60;
        _todaySub = context.DataHub.Subscribe("/api/today", refresh, OnToday);
        _scheduleSub = context.DataHub.Subscribe("/api/schedule", refresh, OnSchedule);
        return Task.FromResult<FrameworkElement>(root);
    }

    private void OnToday(JsonElement? data, bool offline)
    {
        _today = data;
        _todayOffline = offline;
        _todayReceived = true;
        Render();
    }

    private void OnSchedule(JsonElement? data, bool offline)
    {
        _schedule = data;
        _ = offline;
        Render();
    }

    private void Render()
    {
        var body = _body;
        var status = _status;
        if (body == null) return;

        void Apply()
        {
            body.Children.Clear();
            if (status != null)
            {
                status.Visibility = _todayOffline ? Visibility.Visible : Visibility.Collapsed;
                if (_todayOffline)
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

            var now = _ctx?.Now ?? DateTimeOffset.Now;
            var current = CurrentBlockResolver.Resolve(_today, _schedule, now);
            var next = CurrentModeParser.ParseNext(_schedule, current, now.TimeOfDay);
            var placeholder = WidgetPlaceholder.ForBody(
                _todayReceived, _today != null, _todayOffline, current is null, "No current block");
            if (placeholder != null)
            {
                body.Children.Add(Muted(placeholder));
                if (placeholder == "No current block" && next is { } upcomingEmpty)
                    body.Children.Add(NextRow(upcomingEmpty));
                return;
            }

            if (current is { } mode)
                body.Children.Add(CurrentCard(mode));

            if (next is { } upcoming)
                body.Children.Add(NextRow(upcoming));
        }

        if (body.Dispatcher.CheckAccess()) Apply();
        else body.Dispatcher.Invoke(Apply);
    }

    private static Border CurrentCard(CurrentModeParser.ModeBlock mode)
    {
        var stack = new StackPanel();
        if (!string.IsNullOrWhiteSpace(mode.Title))
        {
            stack.Children.Add(new TextBlock
            {
                Text = mode.Title,
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
                TextWrapping = TextWrapping.Wrap
            });
        }

        var range = CurrentModeParser.FormatRange(mode.StartTime, mode.EndTime);
        if (!string.IsNullOrEmpty(range))
        {
            stack.Children.Add(new TextBlock
            {
                Text = range,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0xCB, 0x8B)),
                Margin = new Thickness(0, string.IsNullOrWhiteSpace(mode.Title) ? 0 : 6, 0, 0)
            });
        }

        if (!string.IsNullOrWhiteSpace(mode.EntryAction))
        {
            stack.Children.Add(new TextBlock
            {
                Text = mode.EntryAction,
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0)
            });
        }

        return new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x2A, 0x24)),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10, 12, 10),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x6B, 0xCB, 0x8B)),
            BorderThickness = new Thickness(2, 0, 0, 0),
            Child = stack
        };
    }

    private static StackPanel NextRow(CurrentModeParser.ModeBlock next)
    {
        var row = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        row.Children.Add(new TextBlock
        {
            Text = "Next",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            Margin = new Thickness(0, 0, 0, 4)
        });

        var line = new StackPanel { Orientation = Orientation.Horizontal };
        var range = CurrentModeParser.FormatRange(next.StartTime, next.EndTime);
        if (!string.IsNullOrEmpty(range))
        {
            line.Children.Add(new TextBlock
            {
                Text = range,
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
                Width = 108,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        if (!string.IsNullOrWhiteSpace(next.Title))
        {
            line.Children.Add(new TextBlock
            {
                Text = next.Title,
                FontSize = 14,
                Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        row.Children.Add(line);
        return row;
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
        _todaySub?.Dispose();
        _scheduleSub?.Dispose();
        _todaySub = null;
        _scheduleSub = null;
        return ValueTask.CompletedTask;
    }
}

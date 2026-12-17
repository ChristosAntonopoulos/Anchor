using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Orientation = System.Windows.Controls.Orientation;
using System.Windows.Threading;
using Anchor.Desktop.Sdk;

namespace Anchor.Desktop.Widgets;

internal sealed class ClockWidget : IWidget
{
    private IWidgetContext? _ctx;
    private TextBlock? _time;
    private TextBlock? _date;
    private DispatcherTimer? _timer;
    private bool _format24 = true;
    private bool _showDate = true;

    public WidgetManifest Manifest { get; } = new(
        "clock", "Clock", "1.0.0", (4, 2), (2, 1), Array.Empty<string>(), null);

    public Task<FrameworkElement> InitializeAsync(IWidgetContext context, CancellationToken ct = default)
    {
        _ctx = context;
        if (JsonUtil.IsObject(context.Settings))
        {
            if (JsonUtil.TryBool(context.Settings, "format24h", out var f24)) _format24 = f24;
            if (JsonUtil.TryBool(context.Settings, "showDate", out var sd)) _showDate = sd;
        }

        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16) };
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 4)
        };
        var clockGlyph = UiGlyphs.Icon(UiGlyphs.Clock, 14, new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)));
        if (!UiGlyphs.HasGlyphFont())
            clockGlyph.Text = "◷";
        titleRow.Children.Add(clockGlyph);
        titleRow.Children.Add(new TextBlock
        {
            Text = "  Clock",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            VerticalAlignment = VerticalAlignment.Center
        });
        panel.Children.Add(titleRow);
        _time = new TextBlock
        {
            FontSize = 48,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7))
        };
        _date = new TextBlock
        {
            FontSize = 16,
            Margin = new Thickness(0, 8, 0, 0),
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            Visibility = _showDate ? Visibility.Visible : Visibility.Collapsed
        };
        panel.Children.Add(_time);
        panel.Children.Add(_date);
        Tick();
        ScheduleNextMinute();
        return Task.FromResult<FrameworkElement>(panel);
    }

    public void OnResume() => ScheduleNextMinute();

    public void OnSuspend()
    {
        _timer?.Stop();
        _timer = null;
    }

    private void ScheduleNextMinute()
    {
        _timer?.Stop();
        var now = DateTime.Now;
        var due = now.AddSeconds(60 - now.Second).AddMilliseconds(-now.Millisecond);
        if (due <= now) due = now.AddMinutes(1);
        _timer = new DispatcherTimer { Interval = due - now };
        _timer.Tick += (_, _) =>
        {
            Tick();
            if (_timer != null)
                _timer.Interval = TimeSpan.FromMinutes(1);
        };
        _timer.Start();
    }

    private void Tick()
    {
        var now = DateTime.Now;
        if (_time != null)
            _time.Text = now.ToString(_format24 ? "HH:mm" : "h:mm tt");
        if (_date != null && _showDate)
            _date.Text = now.ToString("dddd, d MMM yyyy");
    }

    public ValueTask DisposeAsync()
    {
        OnSuspend();
        return ValueTask.CompletedTask;
    }
}

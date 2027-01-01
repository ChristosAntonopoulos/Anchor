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

/// <summary>
/// Read-only today's steps on home and window. Count and goal come from
/// GET /api/steps/today. No reporting, goal editing, or health reader.
/// Never fullscreen, never TopMost.
/// </summary>
internal sealed class TodayStepsWidget : IWidget
{
    private StackPanel? _body;
    private TextBlock? _status;
    private IDisposable? _sub;
    private bool _received;

    public WidgetManifest Manifest { get; } = new(
        LayoutWidgetEnsure.TodayStepsType, "Today's steps", "1.0.0", (6, 2), (3, 2),
        new[] { "/api/steps/today" }, 60);

    public Task<FrameworkElement> InitializeAsync(IWidgetContext context, CancellationToken ct = default)
    {
        var root = new DockPanel { Margin = new Thickness(16) };
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 12)
        };
        var mark = UiGlyphs.Icon(UiGlyphs.Forward, 14, new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)));
        if (!UiGlyphs.HasGlyphFont())
            mark.Text = "→";
        titleRow.Children.Add(mark);
        titleRow.Children.Add(new TextBlock
        {
            Text = "  Today's steps",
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

        _sub = context.DataHub.Subscribe("/api/steps/today", Manifest.DefaultRefreshSec ?? 60, OnData);
        return Task.FromResult<FrameworkElement>(root);
    }

    private void OnData(JsonElement? data, bool offline)
    {
        var body = _body;
        var status = _status;
        if (body == null) return;

        void Apply()
        {
            body.Children.Clear();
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
            var snapshot = TodayStepsParser.Parse(data);
            var placeholder = WidgetPlaceholder.ForBody(
                _received, data != null, offline, snapshot is null, "No steps");
            if (placeholder != null)
            {
                body.Children.Add(Muted(placeholder));
                return;
            }

            body.Children.Add(new TextBlock
            {
                Text = TodayStepsParser.Format(snapshot!.Value),
                FontSize = 28,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
                TextWrapping = TextWrapping.Wrap
            });
        }

        if (body.Dispatcher.CheckAccess()) Apply();
        else body.Dispatcher.Invoke(Apply);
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

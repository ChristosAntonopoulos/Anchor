using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using Cursors = System.Windows.Input.Cursors;
using Anchor.Desktop.Core;
using Anchor.Desktop.Sdk;

namespace Anchor.Desktop.Widgets;

/// <summary>
/// Today's habits on home and window. Click a row to check off via the existing
/// discipline check API. Never fullscreen, never TopMost.
/// </summary>
internal sealed class TodayHabitsWidget : IWidget
{
    private IWidgetContext? _ctx;
    private StackPanel? _list;
    private TextBlock? _status;
    private TextBlock? _note;
    private IDisposable? _sub;
    private bool _received;
    private readonly HashSet<string> _busy = new(StringComparer.OrdinalIgnoreCase);

    public WidgetManifest Manifest { get; } = new(
        LayoutWidgetEnsure.TodayHabitsType, "Today's habits", "1.0.0", (10, 4), (4, 2),
        new[] { "/api/discipline" }, 60);

    public Task<FrameworkElement> InitializeAsync(IWidgetContext context, CancellationToken ct = default)
    {
        _ctx = context;
        var root = new DockPanel { Margin = new Thickness(16) };
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 12)
        };
        var mark = UiGlyphs.Icon(UiGlyphs.CheckMark, 14, new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)));
        if (!UiGlyphs.HasGlyphFont())
            mark.Text = "✓";
        titleRow.Children.Add(mark);
        titleRow.Children.Add(new TextBlock
        {
            Text = "  Today's habits",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
            VerticalAlignment = VerticalAlignment.Center
        });
        DockPanel.SetDock(titleRow, Dock.Top);
        root.Children.Add(titleRow);

        _note = new TextBlock
        {
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(0xF0, 0xB0, 0x80)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0),
            Visibility = Visibility.Collapsed
        };
        DockPanel.SetDock(_note, Dock.Bottom);
        root.Children.Add(_note);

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

        _sub = context.DataHub.Subscribe("/api/discipline", Manifest.DefaultRefreshSec ?? 60, OnData);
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
            var items = TodayHabitsParser.Parse(data);
            var emptyCopy = data == null ? "No habits" : "No habit items";
            var placeholder = WidgetPlaceholder.ForBody(
                _received, data != null, offline, items.Count == 0, emptyCopy);
            if (placeholder != null)
            {
                list.Children.Add(Muted(placeholder));
                return;
            }

            string? lastBlock = null;
            foreach (var item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.BlockName)
                    && !string.Equals(item.BlockName, lastBlock, StringComparison.Ordinal))
                {
                    list.Children.Add(new TextBlock
                    {
                        Text = item.BlockName,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8)),
                        Margin = new Thickness(0, lastBlock == null ? 0 : 8, 0, 6)
                    });
                    lastBlock = item.BlockName;
                }

                list.Children.Add(Row(item));
            }
        }

        if (list.Dispatcher.CheckAccess()) Apply();
        else list.Dispatcher.Invoke(Apply);
    }

    private DockPanel Row(TodayHabitsParser.Item item)
    {
        var row = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 8),
            Background = System.Windows.Media.Brushes.Transparent,
            Cursor = HabitCheckOffPolicy.CanCheck(item) ? Cursors.Hand : Cursors.Arrow
        };
        var isCounter = item.Kind == TodayHabitsParser.Kind.Counter;
        var done = !isCounter && item.ToggleDone;

        UIElement lead;
        if (isCounter)
        {
            lead = new TextBlock
            {
                Text = TodayHabitsParser.FormatStatus(item),
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0xCB, 0x8B)),
                MinWidth = 28,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }
        else
        {
            var glyph = UiGlyphs.Icon(
                done ? UiGlyphs.CheckMark : UiGlyphs.CircleRing,
                16,
                new SolidColorBrush(done
                    ? Color.FromRgb(0x6B, 0xCB, 0x8B)
                    : Color.FromRgb(0x8B, 0x98, 0xA8)));
            glyph.Width = 22;
            if (!UiGlyphs.HasGlyphFont())
                glyph.Text = done ? "✓" : "○";
            lead = glyph;
        }

        DockPanel.SetDock(lead, Dock.Left);
        row.Children.Add(lead);

        var status = new TextBlock
        {
            Text = isCounter ? string.Empty : TodayHabitsParser.FormatStatus(item),
            FontSize = 13,
            Foreground = new SolidColorBrush(done
                ? Color.FromRgb(0x6B, 0xCB, 0x8B)
                : Color.FromRgb(0x8B, 0x98, 0xA8)),
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(status, Dock.Right);
        row.Children.Add(status);

        row.Children.Add(new TextBlock
        {
            Text = item.Name,
            FontSize = 16,
            TextDecorations = done ? TextDecorations.Strikethrough : null,
            Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (HabitCheckOffPolicy.CanCheck(item))
        {
            row.MouseLeftButtonUp += async (_, e) =>
            {
                e.Handled = true;
                await CheckOffAsync(item, row).ConfigureAwait(true);
            };
        }

        return row;
    }

    private async Task CheckOffAsync(TodayHabitsParser.Item item, DockPanel row)
    {
        var key = $"{item.BlockId}/{item.ItemId}";
        if (!_busy.Add(key)) return;

        row.Opacity = 0.6;
        try
        {
            var service = _ctx?.HabitCheck;
            if (service == null)
            {
                ShowNote(HabitCheckOffPolicy.FailureNote);
                return;
            }

            var result = await service.SubmitAsync(item).ConfigureAwait(true);
            if (result.Ok)
            {
                ShowNote(null);
                return;
            }

            ShowNote(string.IsNullOrWhiteSpace(result.Error)
                ? HabitCheckOffPolicy.FailureNote
                : result.Error);
        }
        catch (Exception ex)
        {
            AppLog.Error("TodayHabitsWidget.CheckOff", ex);
            ShowNote(HabitCheckOffPolicy.FailureNote);
        }
        finally
        {
            _busy.Remove(key);
            row.Opacity = 1;
        }
    }

    private void ShowNote(string? text)
    {
        var note = _note;
        if (note == null) return;

        void Apply()
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                note.Text = string.Empty;
                note.Visibility = Visibility.Collapsed;
                return;
            }

            note.Text = text;
            note.Visibility = Visibility.Visible;
        }

        if (note.Dispatcher.CheckAccess()) Apply();
        else note.Dispatcher.Invoke(Apply);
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

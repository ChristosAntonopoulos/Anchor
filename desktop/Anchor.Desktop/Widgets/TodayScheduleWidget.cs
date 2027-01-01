using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using Brushes = System.Windows.Media.Brushes;
using Cursors = System.Windows.Input.Cursors;
using Anchor.Desktop.Core;
using Anchor.Desktop.Sdk;

namespace Anchor.Desktop.Widgets;

/// <summary>
/// Today's schedule on home and window. Checklist items under a block toggle
/// via PATCH. Empty checklist leaves the block as-is. Never fullscreen, never TopMost.
/// </summary>
internal sealed class TodayScheduleWidget : IWidget
{
    private IWidgetContext? _ctx;
    private StackPanel? _list;
    private TextBlock? _status;
    private TextBlock? _note;
    private IDisposable? _scheduleSub;
    private IDisposable? _todaySub;
    private JsonElement? _schedule;
    private JsonElement? _today;
    private bool _scheduleOffline;
    private bool _scheduleReceived;
    private readonly HashSet<string> _busy = new(StringComparer.OrdinalIgnoreCase);

    public WidgetManifest Manifest { get; } = new(
        LayoutWidgetEnsure.TodayScheduleType, "Today's schedule", "1.0.0", (10, 4), (4, 2),
        new[] { "/api/schedule", "/api/today" }, 60);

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
            Text = "  Today's schedule",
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
            var now = _ctx?.Now ?? DateTimeOffset.Now;
            var current = CurrentBlockResolver.ResolveScheduleBlock(_today, _schedule, now);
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
                list.Children.Add(BlockCard(block, isCurrent));
            }
        }

        if (list.Dispatcher.CheckAccess()) Apply();
        else list.Dispatcher.Invoke(Apply);
    }

    private Border BlockCard(TodayScheduleParser.Block block, bool isCurrent)
    {
        var stack = new StackPanel();
        stack.Children.Add(BlockHeader(block, isCurrent));

        var items = block.ChecklistItems ?? Array.Empty<TodayScheduleParser.ChecklistItem>();
        if (items.Count > 0)
        {
            foreach (var item in items)
                stack.Children.Add(ChecklistRow(block.Id, item));
        }

        return new Border
        {
            Background = isCurrent
                ? new SolidColorBrush(Color.FromRgb(0x1C, 0x2A, 0x24))
                : Brushes.Transparent,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(isCurrent ? 8 : 0, 6, 8, 6),
            Margin = new Thickness(0, 0, 0, 6),
            Child = stack,
            BorderBrush = isCurrent
                ? new SolidColorBrush(Color.FromRgb(0x6B, 0xCB, 0x8B))
                : Brushes.Transparent,
            BorderThickness = isCurrent ? new Thickness(2, 0, 0, 0) : new Thickness(0)
        };
    }

    private static DockPanel BlockHeader(TodayScheduleParser.Block block, bool isCurrent)
    {
        var range = TodayScheduleParser.FormatRange(block.StartTime, block.EndTime);
        var titleColor = block.Skipped
            ? Color.FromRgb(0x8B, 0x98, 0xA8)
            : Color.FromRgb(0xE8, 0xEE, 0xF7);
        var timeColor = isCurrent
            ? Color.FromRgb(0x6B, 0xCB, 0x8B)
            : Color.FromRgb(0x8B, 0x98, 0xA8);

        var body = new DockPanel { LastChildFill = true };
        if (!string.IsNullOrEmpty(range))
        {
            var time = new TextBlock
            {
                Text = range,
                FontSize = 14,
                FontWeight = isCurrent ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = new SolidColorBrush(timeColor),
                Width = 108,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(time, Dock.Left);
            body.Children.Add(time);
        }

        if (isCurrent)
        {
            var now = new TextBlock
            {
                Text = "Now",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x6B, 0xCB, 0x8B)),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(now, Dock.Right);
            body.Children.Add(now);
        }

        body.Children.Add(new TextBlock
        {
            Text = block.Skipped ? $"{block.Title} (skipped)" : block.Title,
            FontSize = isCurrent ? 18 : 16,
            FontWeight = isCurrent ? FontWeights.SemiBold : FontWeights.Normal,
            TextDecorations = block.Skipped ? TextDecorations.Strikethrough : null,
            Foreground = new SolidColorBrush(isCurrent ? Color.FromRgb(0xE8, 0xEE, 0xF7) : titleColor),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        });

        return body;
    }

    private DockPanel ChecklistRow(string blockId, TodayScheduleParser.ChecklistItem item)
    {
        var canToggle = ScheduleChecklistCheckOffPolicy.CanToggle(blockId, item);
        var done = item.Completed;
        var row = new DockPanel
        {
            Margin = new Thickness(12, 4, 0, 0),
            Background = Brushes.Transparent,
            Cursor = canToggle ? Cursors.Hand : Cursors.Arrow
        };

        var mark = UiGlyphs.Icon(
            done ? UiGlyphs.CheckMark : UiGlyphs.CircleRing,
            14,
            new SolidColorBrush(done
                ? Color.FromRgb(0x6B, 0xCB, 0x8B)
                : Color.FromRgb(0x8B, 0x98, 0xA8)));
        mark.Width = 20;
        if (!UiGlyphs.HasGlyphFont())
            mark.Text = done ? "✓" : "○";
        DockPanel.SetDock(mark, Dock.Left);
        row.Children.Add(mark);

        var state = new TextBlock
        {
            Text = done ? "Done" : "Open",
            FontSize = 12,
            Foreground = new SolidColorBrush(done
                ? Color.FromRgb(0x6B, 0xCB, 0x8B)
                : Color.FromRgb(0x8B, 0x98, 0xA8)),
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(state, Dock.Right);
        row.Children.Add(state);

        row.Children.Add(new TextBlock
        {
            Text = item.Title,
            FontSize = 14,
            TextDecorations = done ? TextDecorations.Strikethrough : null,
            Foreground = new SolidColorBrush(done
                ? Color.FromRgb(0x8B, 0x98, 0xA8)
                : Color.FromRgb(0xE8, 0xEE, 0xF7)),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (canToggle)
        {
            row.MouseLeftButtonUp += async (_, e) =>
            {
                e.Handled = true;
                await ToggleAsync(blockId, item, row).ConfigureAwait(true);
            };
        }

        return row;
    }

    private async Task ToggleAsync(
        string blockId,
        TodayScheduleParser.ChecklistItem item,
        DockPanel row)
    {
        if (!ScheduleChecklistCheckOffPolicy.CanToggle(blockId, item)) return;

        var key = $"{blockId.Trim()}/{item.Id.Trim()}";
        if (!_busy.Add(key)) return;

        row.Opacity = 0.6;
        try
        {
            var service = _ctx?.ScheduleChecklist;
            if (service == null)
            {
                ShowNote(ScheduleChecklistCheckOffPolicy.FailureNote);
                return;
            }

            var result = await service.ToggleAsync(blockId, item).ConfigureAwait(true);
            if (result.Ok)
            {
                ShowNote(null);
                return;
            }

            ShowNote(string.IsNullOrWhiteSpace(result.Error)
                ? ScheduleChecklistCheckOffPolicy.FailureNote
                : result.Error);
        }
        catch (Exception ex)
        {
            AppLog.Error("TodayScheduleWidget.Toggle", ex);
            ShowNote(ScheduleChecklistCheckOffPolicy.FailureNote);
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
        _scheduleSub?.Dispose();
        _todaySub?.Dispose();
        _scheduleSub = null;
        _todaySub = null;
        return ValueTask.CompletedTask;
    }
}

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

/// <summary>
/// Today's top 3 on home and window. Click an open circle or title to POST
/// complete. Never fullscreen, never TopMost. No uncomplete.
/// </summary>
internal sealed class TodayTop3Widget : IWidget
{
    private IWidgetContext? _ctx;
    private StackPanel? _list;
    private TextBlock? _status;
    private TextBlock? _note;
    private QuickAddTaskPanel? _quickAdd;
    private IDisposable? _sub;
    private IDisposable? _openSub;
    private IDisposable? _dismissSub;
    private bool _received;
    private readonly HashSet<string> _busy = new(StringComparer.OrdinalIgnoreCase);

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
            var items = TodayTop3Parser.Parse(data);

            var emptyCopy = data == null ? "No tasks" : "No focus tasks";
            var placeholder = WidgetPlaceholder.ForBody(
                _received, data != null, offline, items.Count == 0, emptyCopy);
            if (placeholder != null)
            {
                list.Children.Add(Muted(placeholder));
                return;
            }

            foreach (var item in TodayTop3Parser.Top3(items))
                list.Children.Add(Row(item));
        }

        if (list.Dispatcher.CheckAccess()) Apply();
        else list.Dispatcher.Invoke(Apply);
    }

    private DockPanel Row(TodayTop3Parser.Item item)
    {
        var canComplete = TaskCheckOffPolicy.CanComplete(item);
        var row = new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 10),
            Background = System.Windows.Media.Brushes.Transparent,
            Cursor = canComplete ? Cursors.Hand : Cursors.Arrow
        };
        var mark = UiGlyphs.Icon(
            item.Done ? UiGlyphs.CheckMark : UiGlyphs.CircleRing,
            16,
            new SolidColorBrush(item.Done
                ? Color.FromRgb(0x6B, 0xCB, 0x8B)
                : Color.FromRgb(0x8B, 0x98, 0xA8)));
        mark.Width = 22;
        if (!UiGlyphs.HasGlyphFont())
            mark.Text = item.Done ? "✓" : "○";
        DockPanel.SetDock(mark, Dock.Left);
        row.Children.Add(mark);

        var title = new TextBlock
        {
            Text = item.Title,
            FontSize = 18,
            TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
            Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(title);

        if (canComplete)
        {
            row.MouseLeftButtonUp += async (_, e) =>
            {
                e.Handled = true;
                await CompleteAsync(item, row).ConfigureAwait(true);
            };
        }

        return row;
    }

    private async Task CompleteAsync(TodayTop3Parser.Item item, DockPanel row)
    {
        if (!TaskCheckOffPolicy.CanComplete(item)) return;

        var key = item.Id.Trim();
        if (!_busy.Add(key)) return;

        row.Opacity = 0.6;
        try
        {
            var service = _ctx?.TaskCheck;
            if (service == null)
            {
                ShowNote(TaskCheckOffPolicy.FailureNote);
                return;
            }

            var result = await service.SubmitAsync(item).ConfigureAwait(true);
            if (result.Ok)
            {
                ShowNote(null);
                return;
            }

            ShowNote(string.IsNullOrWhiteSpace(result.Error)
                ? TaskCheckOffPolicy.FailureNote
                : result.Error);
        }
        catch (Exception ex)
        {
            AppLog.Error("TodayTop3Widget.Complete", ex);
            ShowNote(TaskCheckOffPolicy.FailureNote);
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

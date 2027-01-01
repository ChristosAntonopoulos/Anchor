using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;
using Orientation = System.Windows.Controls.Orientation;
using Cursors = System.Windows.Input.Cursors;
using Anchor.Desktop.Core;

namespace Anchor.Desktop.Host;

/// <summary>
/// Small dismissible title + category input. Esc or the close button hides it immediately.
/// Never fullscreen and never TopMost.
/// </summary>
internal sealed class QuickAddTaskPanel : StackPanel
{
    private readonly QuickAddTaskService? _service;
    private readonly TextBox _title = new();
    private readonly TextBlock _note = new();
    private readonly Dictionary<string, Button> _categoryButtons = new(StringComparer.OrdinalIgnoreCase);
    private string _category = QuickAddTaskPolicy.DefaultCategory;
    private bool _busy;

    public event Action? Dismissed;
    public bool IsOpen => Visibility == Visibility.Visible;

    public QuickAddTaskPanel(QuickAddTaskService? service)
    {
        _service = service;
        Margin = new Thickness(0, 8, 0, 0);
        Visibility = Visibility.Collapsed;

        _title.FontSize = 14;
        _title.Padding = new Thickness(8, 6, 8, 6);
        _title.Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x14));
        _title.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7));
        _title.BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x27, 0x33));
        _title.CaretBrush = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7));
        _title.MaxLength = QuickAddTaskPolicy.MaxTitleLength;
        _title.ToolTip = "Task title";

        var cats = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        foreach (var cat in QuickAddTaskPolicy.Categories)
        {
            var btn = new Button
            {
                Content = cat,
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(8, 4, 8, 4),
                Cursor = Cursors.Hand,
                Tag = cat
            };
            DesktopButtonChrome.ApplyCategory(btn);
            btn.Click += (_, _) => SelectCategory(cat);
            _categoryButtons[cat] = btn;
            cats.Children.Add(btn);
        }

        var actions = new DockPanel { Margin = new Thickness(0, 4, 0, 0), LastChildFill = false };
        var close = MakeAction("×", "Close (Esc)");
        close.Click += (_, _) => Dismiss();
        DockPanel.SetDock(close, Dock.Right);
        actions.Children.Add(close);

        var add = MakeAction("Add", "Save task");
        add.Click += async (_, _) => await SubmitAsync().ConfigureAwait(true);
        DockPanel.SetDock(add, Dock.Right);
        actions.Children.Add(add);

        _note.FontSize = 12;
        _note.Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8));
        _note.TextWrapping = TextWrapping.Wrap;
        _note.Margin = new Thickness(0, 6, 0, 0);
        _note.Visibility = Visibility.Collapsed;

        Children.Add(_title);
        Children.Add(cats);
        Children.Add(actions);
        Children.Add(_note);

        SelectCategory(QuickAddTaskPolicy.DefaultCategory);

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Dismiss();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                _ = SubmitAsync();
                e.Handled = true;
            }
        };
    }

    public void Open()
    {
        Visibility = Visibility.Visible;
        _note.Visibility = Visibility.Collapsed;
        _note.Text = string.Empty;
        Dispatcher.BeginInvoke(() =>
        {
            _title.Focus();
            Keyboard.Focus(_title);
        });
    }

    public void Dismiss()
    {
        Visibility = Visibility.Collapsed;
        _title.Text = string.Empty;
        _note.Text = string.Empty;
        _note.Visibility = Visibility.Collapsed;
        _busy = false;
        try { Dismissed?.Invoke(); }
        catch (Exception ex) { AppLog.Error("QuickAddTaskPanel.Dismissed", ex); }
    }

    private async Task SubmitAsync()
    {
        if (_busy) return;
        if (_service == null)
        {
            ShowNote("Can't reach Anchor", warn: true);
            return;
        }

        _busy = true;
        try
        {
            var result = await _service.SubmitAsync(_title.Text, _category).ConfigureAwait(true);
            if (!result.Ok)
            {
                ShowNote(result.Error ?? "Could not save the task", warn: true);
                return;
            }

            _title.Text = string.Empty;
            ShowNote(result.Note, warn: result.SavedToInbox);
            _title.Focus();
        }
        catch (Exception ex)
        {
            AppLog.Error("QuickAddTaskPanel.Submit", ex);
            ShowNote("Could not save the task", warn: true);
        }
        finally
        {
            _busy = false;
        }
    }

    private void SelectCategory(string category)
    {
        _category = QuickAddTaskPolicy.NormalizeCategory(category);
        foreach (var (key, btn) in _categoryButtons)
        {
            var on = string.Equals(key, _category, StringComparison.OrdinalIgnoreCase);
            btn.Background = new SolidColorBrush(on
                ? Color.FromRgb(
                    DesktopButtonTheme.CategorySelectedSurfaceRgb.R,
                    DesktopButtonTheme.CategorySelectedSurfaceRgb.G,
                    DesktopButtonTheme.CategorySelectedSurfaceRgb.B)
                : Color.FromRgb(
                    DesktopButtonTheme.SurfaceRgb.R,
                    DesktopButtonTheme.SurfaceRgb.G,
                    DesktopButtonTheme.SurfaceRgb.B));
            btn.Foreground = new SolidColorBrush(on
                ? Color.FromRgb(
                    DesktopButtonTheme.CategorySelectedTextRgb.R,
                    DesktopButtonTheme.CategorySelectedTextRgb.G,
                    DesktopButtonTheme.CategorySelectedTextRgb.B)
                : Color.FromRgb(
                    DesktopButtonTheme.TextRgb.R,
                    DesktopButtonTheme.TextRgb.G,
                    DesktopButtonTheme.TextRgb.B));
            btn.BorderBrush = new SolidColorBrush(Color.FromRgb(
                DesktopButtonTheme.BorderRgb.R,
                DesktopButtonTheme.BorderRgb.G,
                DesktopButtonTheme.BorderRgb.B));
        }
    }

    private void ShowNote(string text, bool warn)
    {
        _note.Text = text;
        _note.Foreground = new SolidColorBrush(warn
            ? Color.FromRgb(0xF0, 0xB0, 0x80)
            : Color.FromRgb(0x8B, 0x98, 0xA8));
        _note.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private static Button MakeAction(string label, string tip)
    {
        var btn = new Button
        {
            Content = label,
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(10, 4, 10, 4),
            Cursor = Cursors.Hand,
            ToolTip = tip
        };
        DesktopButtonChrome.Apply(btn);
        return btn;
    }
}

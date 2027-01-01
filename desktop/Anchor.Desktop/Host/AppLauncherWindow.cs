using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using Cursors = System.Windows.Input.Cursors;
using Anchor.Desktop.Core;
using Anchor.Desktop.Launcher;

namespace Anchor.Desktop.Host;

/// <summary>
/// Small normal pin list. Not fullscreen, never TopMost, never an overlay.
/// Esc, Alt+F4, or Close dismiss immediately. Activating a pin launches it
/// through the existing AppLauncher, then closes this window.
/// </summary>
internal sealed class AppLauncherWindow : Window
{
    private readonly StackPanel _list = new();
    private readonly TextBlock _empty = new();
    private bool _forceClose;
    private bool _dismissing;

    public event Action<PinDto>? PinActivated;

    public AppLauncherWindow()
    {
        Title = LauncherHotkeyPolicy.WindowTitle;
        Width = 360;
        Height = 420;
        MinWidth = 280;
        MinHeight = 240;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.SingleBorderWindow;
        WindowState = WindowState.Normal;
        ResizeMode = ResizeMode.CanResize;
        ShowInTaskbar = true;
        Topmost = false;
        ShowActivated = true;
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x14));
        if (AppIcon.Wpf != null)
            Icon = AppIcon.Wpf;

        var heading = new TextBlock
        {
            Text = LauncherHotkeyPolicy.WindowTitle,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
            Margin = new Thickness(0, 0, 0, 8)
        };

        _empty.Text = LauncherHotkeyPolicy.EmptyPinsText;
        _empty.Foreground = new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA8));
        _empty.Margin = new Thickness(0, 8, 0, 8);
        _empty.Visibility = Visibility.Collapsed;

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _list
        };
        DesktopScrollBarChrome.Apply(scroll);

        var close = new Button
        {
            Content = LauncherHotkeyPolicy.CloseButtonText,
            Margin = new Thickness(0, 12, 0, 0),
            Padding = new Thickness(12, 6, 12, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            Cursor = Cursors.Hand,
            ToolTip = "Close (Esc)",
            Background = new SolidColorBrush(Color.FromRgb(0x15, 0x1B, 0x24)),
            Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x27, 0x33))
        };
        DesktopButtonChrome.Apply(close);
        close.Click += (_, _) => DismissNow();

        var body = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(heading, Dock.Top);
        DockPanel.SetDock(close, Dock.Bottom);
        DockPanel.SetDock(_empty, Dock.Top);
        body.Children.Add(heading);
        body.Children.Add(close);
        body.Children.Add(_empty);
        body.Children.Add(scroll);
        Content = body;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DismissNow();
                e.Handled = true;
            }
        };

        Closing += (_, e) =>
        {
            if (_forceClose) return;
            e.Cancel = true;
            DismissNow();
        };

        DesktopTitleBarChrome.Attach(this);
    }

    public void ShowPins(IReadOnlyList<PinDto> pins)
    {
        Topmost = false;
        WindowState = WindowState.Normal;
        Render(pins);
        if (!IsVisible)
            Show();
        Activate();
    }

    public void DismissNow()
    {
        _dismissing = true;
        try { Hide(); }
        catch { /* ignore */ }
        _dismissing = false;
    }

    public void ForceClose()
    {
        _forceClose = true;
        try { DismissNow(); } catch { /* ignore */ }
        try { Close(); } catch { /* ignore */ }
    }

    private void Render(IReadOnlyList<PinDto> pins)
    {
        _list.Children.Clear();
        if (pins == null || pins.Count == 0)
        {
            _empty.Visibility = Visibility.Visible;
            return;
        }

        _empty.Visibility = Visibility.Collapsed;
        foreach (var pin in pins)
        {
            var captured = pin;
            var row = new Button
            {
                Content = LauncherHotkeyPolicy.PinLabel(pin.Label, pin.Id),
                Margin = new Thickness(0, 0, 0, 6),
                Padding = new Thickness(12, 8, 12, 8),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromRgb(0x15, 0x1B, 0x24)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x27, 0x33))
            };
            DesktopButtonChrome.Apply(row);
            row.Click += (_, _) => ActivatePin(captured);
            _list.Children.Add(row);
        }
    }

    private void ActivatePin(PinDto pin)
    {
        if (_dismissing) return;
        try { PinActivated?.Invoke(pin); }
        catch (Exception ex) { AppLog.Error("AppLauncherWindow.PinActivated", ex); }
        DismissNow();
    }
}

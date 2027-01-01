using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using Cursors = System.Windows.Input.Cursors;
using Anchor.Desktop.Core;

namespace Anchor.Desktop.Host;

/// <summary>
/// Small normal remaining-time window. Not fullscreen, never TopMost, never an overlay.
/// Esc, Alt+F4, or Close/Stop dismiss immediately.
/// </summary>
internal sealed class FocusTimerWindow : Window
{
    private readonly TextBlock _remaining = new();
    private bool _forceClose;
    private bool _dismissing;

    public event Action? StopRequested;

    public FocusTimerWindow()
    {
        Title = FocusTimerPolicy.WindowTitle;
        Width = 280;
        Height = 160;
        MinWidth = 240;
        MinHeight = 140;
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.SingleBorderWindow;
        WindowState = WindowState.Normal;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = true;
        Topmost = false;
        ShowActivated = false;
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x14));
        if (AppIcon.Wpf != null)
            Icon = AppIcon.Wpf;

        PlaceBottomRight();

        _remaining.FontSize = 36;
        _remaining.FontWeight = FontWeights.SemiBold;
        _remaining.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7));
        _remaining.HorizontalAlignment = HorizontalAlignment.Center;
        _remaining.Text = FocusTimerPolicy.FormatRemaining(0);

        var stop = new Button
        {
            Content = FocusTimerPolicy.CloseButtonText,
            Margin = new Thickness(0, 12, 0, 0),
            Padding = new Thickness(12, 6, 12, 6),
            HorizontalAlignment = HorizontalAlignment.Center,
            Cursor = Cursors.Hand,
            ToolTip = "Stop and close (Esc)",
            Background = new SolidColorBrush(Color.FromRgb(0x15, 0x1B, 0x24)),
            Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEE, 0xF7)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x27, 0x33))
        };
        DesktopButtonChrome.Apply(stop);
        stop.Click += (_, _) => RequestStop();

        var body = new StackPanel
        {
            Margin = new Thickness(16),
            Orientation = Orientation.Vertical,
            VerticalAlignment = VerticalAlignment.Center
        };
        body.Children.Add(_remaining);
        body.Children.Add(stop);
        Content = body;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                RequestStop();
                e.Handled = true;
            }
        };

        Closing += (_, e) =>
        {
            if (_forceClose) return;
            e.Cancel = true;
            RequestStop();
        };

        DesktopTitleBarChrome.Attach(this);
    }

    public void ShowRemaining(int remainingSeconds)
    {
        Topmost = false;
        WindowState = WindowState.Normal;
        _remaining.Text = FocusTimerPolicy.WindowRemainingText(remainingSeconds);
        if (!IsVisible)
            Show();
    }

    public void UpdateRemaining(int remainingSeconds)
    {
        Topmost = false;
        _remaining.Text = FocusTimerPolicy.WindowRemainingText(remainingSeconds);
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

    private void RequestStop()
    {
        if (_dismissing) return;
        try { StopRequested?.Invoke(); }
        catch (Exception ex) { AppLog.Error("FocusTimerWindow.StopRequested", ex); }
        DismissNow();
    }

    private void PlaceBottomRight()
    {
        try
        {
            var work = SystemParameters.WorkArea;
            Left = work.Right - Width - 24;
            Top = work.Bottom - Height - 24;
        }
        catch
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }
}

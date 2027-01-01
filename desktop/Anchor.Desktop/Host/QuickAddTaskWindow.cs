using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace Anchor.Desktop.Host;

/// <summary>
/// Small tray fallback for the same quick-add input. Not fullscreen, never TopMost.
/// Esc or close dismisses immediately.
/// </summary>
internal sealed class QuickAddTaskWindow : Window
{
    private readonly QuickAddTaskPanel _panel;
    private bool _forceClose;

    public QuickAddTaskWindow(QuickAddTaskService service)
    {
        Title = "Quick add task";
        Width = 380;
        Height = 220;
        MinWidth = 320;
        MinHeight = 200;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.ToolWindow;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = false;
        ShowActivated = true;
        Background = new SolidColorBrush(Color.FromRgb(0x0B, 0x0F, 0x14));
        if (AppIcon.Wpf != null)
            Icon = AppIcon.Wpf;

        _panel = new QuickAddTaskPanel(service)
        {
            Margin = new Thickness(16)
        };
        _panel.Dismissed += Hide;
        Content = _panel;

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

    public void ShowInput()
    {
        Topmost = false;
        WindowState = WindowState.Normal;
        if (!IsVisible)
            Show();
        _panel.Open();
        Activate();
    }

    public void DismissNow()
    {
        _panel.Dismiss();
        Hide();
    }

    public void ForceClose()
    {
        _forceClose = true;
        try { DismissNow(); } catch { /* ignore */ }
        Close();
    }
}

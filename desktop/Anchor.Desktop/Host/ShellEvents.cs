namespace Anchor.Desktop.Host;

/// <summary>
/// Hidden NativeWindow that receives TaskbarCreated, display/DPI/power messages.
/// </summary>
internal sealed class ShellEvents : NativeWindow, IDisposable
{
    private readonly uint _taskbarCreated;
    private bool _disposed;

    public event Action? TaskbarCreated;
    public event Action? DisplayChanged;
    public event Action? DpiChanged;
    public event Action? PowerResume;

    public ShellEvents()
    {
        _taskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        CreateHandle(new CreateParams
        {
            Caption = "Anchor.Desktop.ShellEvents",
            Style = 0
        });
    }

    protected override void WndProc(ref Message m)
    {
        try
        {
            if (m.Msg == _taskbarCreated)
            {
                TaskbarCreated?.Invoke();
            }
            else if (m.Msg == NativeMethods.WM_DISPLAYCHANGE)
            {
                DisplayChanged?.Invoke();
            }
            else if (m.Msg == NativeMethods.WM_DPICHANGED)
            {
                DpiChanged?.Invoke();
            }
            else if (m.Msg == NativeMethods.WM_POWERBROADCAST && m.WParam.ToInt32() == 0x12 /* PBT_APMRESUMEAUTOMATIC */)
            {
                PowerResume?.Invoke();
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("ShellEvents.WndProc", ex);
        }

        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { DestroyHandle(); } catch { /* ignore */ }
    }
}

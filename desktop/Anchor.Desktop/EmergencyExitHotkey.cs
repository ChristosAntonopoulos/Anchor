namespace Anchor.Desktop;

/// <summary>
/// Global Ctrl+Alt+Shift+Q via RegisterHotKey. This is not a keyboard/mouse hook
/// and does not swallow other input. The window is message-only and never shown.
/// </summary>
internal sealed class EmergencyExitHotkey : NativeWindow, IDisposable
{
    private readonly Action _onExit;
    private bool _registered;
    private bool _disposed;

    public bool IsRegistered => _registered;

    public EmergencyExitHotkey(Action onExit)
    {
        _onExit = onExit;
        CreateHandle(new CreateParams
        {
            Caption = "Anchor.Desktop.EmergencyExitHotkey",
            Parent = NativeMethods.HWND_MESSAGE,
            Style = 0
        });

        try
        {
            _registered = NativeMethods.RegisterHotKey(
                Handle,
                PcSafety.EmergencyExitHotkeyId,
                PcSafety.EmergencyExitModifiers,
                PcSafety.EmergencyExitVirtualKey);
        }
        catch (Exception ex)
        {
            AppLog.Error("RegisterHotKey Ctrl+Alt+Shift+Q threw", ex);
            _registered = false;
        }

        if (_registered)
            AppLog.Info("Emergency exit hotkey registered: Ctrl+Alt+Shift+Q");
        else
            AppLog.Error(
                "RegisterHotKey Ctrl+Alt+Shift+Q failed — tray Exit still works",
                new InvalidOperationException("RegisterHotKey returned false"));
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == PcSafety.EmergencyExitHotkeyId)
        {
            // RegisterHotKey already bound this id to Ctrl+Alt+Shift+Q.
            try { _onExit(); }
            catch (Exception ex) { AppLog.Error("EmergencyExitHotkey", ex); }
            return;
        }

        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_registered)
        {
            try { NativeMethods.UnregisterHotKey(Handle, PcSafety.EmergencyExitHotkeyId); }
            catch { /* ignore */ }
            _registered = false;
        }

        try { DestroyHandle(); }
        catch { /* ignore */ }
    }
}

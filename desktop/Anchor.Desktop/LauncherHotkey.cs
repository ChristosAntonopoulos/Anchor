using Anchor.Desktop.Core;

namespace Anchor.Desktop;

/// <summary>
/// Global launcher chord via RegisterHotKey. This is not a keyboard/mouse hook
/// and does not swallow other input. The window is message-only and never shown.
/// Register failure leaves the tray usable.
/// </summary>
internal sealed class LauncherHotkey : NativeWindow, IDisposable
{
    private readonly Action _onHotkey;
    private bool _registered;
    private bool _disposed;
    private uint _modifiers;
    private uint _virtualKey;

    public bool IsRegistered => _registered;

    public LauncherHotkey(Action onHotkey)
    {
        _onHotkey = onHotkey;
        CreateHandle(new CreateParams
        {
            Caption = "Anchor.Desktop.LauncherHotkey",
            Parent = NativeMethods.HWND_MESSAGE,
            Style = 0
        });
    }

    public bool TryRegister(uint modifiers, uint virtualKey)
    {
        if (_disposed) return false;
        Unregister();

        try
        {
            _registered = NativeMethods.RegisterHotKey(
                Handle,
                LauncherHotkeyPolicy.HotkeyId,
                modifiers,
                virtualKey);
        }
        catch (Exception ex)
        {
            AppLog.Error("RegisterHotKey launcher threw", ex);
            _registered = false;
        }

        if (_registered)
        {
            _modifiers = modifiers;
            _virtualKey = virtualKey;
            AppLog.Info("Launcher hotkey registered from shell-config");
        }
        else
        {
            _modifiers = 0;
            _virtualKey = 0;
            AppLog.Error(
                "RegisterHotKey launcher failed — tray Open launcher still works",
                new InvalidOperationException("RegisterHotKey returned false"));
        }

        return _registered;
    }

    public void Unregister()
    {
        if (!_registered) return;
        try { NativeMethods.UnregisterHotKey(Handle, LauncherHotkeyPolicy.HotkeyId); }
        catch { /* ignore */ }
        _registered = false;
        _modifiers = 0;
        _virtualKey = 0;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == LauncherHotkeyPolicy.HotkeyId)
        {
            try { _onHotkey(); }
            catch (Exception ex) { AppLog.Error("LauncherHotkey", ex); }
            return;
        }

        base.WndProc(ref m);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Unregister();
        try { DestroyHandle(); }
        catch { /* ignore */ }
    }
}

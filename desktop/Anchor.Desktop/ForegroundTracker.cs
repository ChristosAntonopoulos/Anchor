using System.Diagnostics;

namespace Anchor.Desktop;

internal sealed class ForegroundTracker : IDisposable
{
    private NativeMethods.WinEventDelegate? _callback;
    private IntPtr _hook = IntPtr.Zero;

    public string CurrentProcess { get; private set; } = string.Empty;
    public string CurrentKey { get; private set; } = string.Empty;
    public string CurrentCategory { get; private set; } = "process";
    public int CurrentPid { get; private set; }

    public event Action? Changed;

    public void Start()
    {
        _callback = OnWinEvent;
        _hook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _callback,
            0,
            0,
            NativeMethods.WINEVENT_OUTOFCONTEXT);
        Refresh(NativeMethods.GetForegroundWindow());
    }

    public SynchronizationContext? SyncContext { get; set; }

    private void OnWinEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (hwnd == IntPtr.Zero) return;
        void Apply() => Refresh(hwnd);
        var sync = SyncContext;
        if (sync != null)
        {
            try { sync.Post(_ => Apply(), null); }
            catch { Apply(); }
        }
        else
        {
            Apply();
        }
    }

    public void Refresh(IntPtr hwnd)
    {
        try
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return;
            using var proc = Process.GetProcessById((int)pid);
            var name = (proc.ProcessName ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(name)) return;

            // Never track ourselves.
            if (name is "anchor.desktop") return;

            CurrentPid = (int)pid;
            CurrentProcess = name;
            if (BrowserDomainReader.IsBrowser(name))
            {
                var domain = BrowserDomainReader.TryGetDomain(hwnd);
                if (!string.IsNullOrWhiteSpace(domain))
                {
                    CurrentKey = domain!;
                    CurrentCategory = "domain";
                }
                else
                {
                    CurrentKey = name + ".exe";
                    CurrentCategory = "process";
                }
            }
            else
            {
                CurrentKey = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".exe";
                CurrentCategory = "process";
            }

            Changed?.Invoke();
        }
        catch
        {
            // Process may have exited.
        }
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }

        // Keep delegate alive until unhooked.
        GC.KeepAlive(_callback);
    }
}

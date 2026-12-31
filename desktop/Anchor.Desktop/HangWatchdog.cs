using System.Diagnostics;

namespace Anchor.Desktop;

/// <summary>
/// Background hang watchdog. If the UI message loop stops pulsing, hide this
/// process's windows and exit so the normal Windows desktop stays usable.
/// Does not kill other processes, does not hook input, and does not cover the PC.
/// </summary>
internal sealed class HangWatchdog : IDisposable
{
    private readonly object _gate = new();
    private readonly Thread _thread;
    private long _lastBeatUtcTicks;
    private long _lastLoopUtcTicks;
    private int _recovering;
    private bool _disposed;
    private bool _started;

    public HangWatchdog()
    {
        _thread = new Thread(Loop)
        {
            IsBackground = true,
            Name = "Anchor.HangWatchdog"
        };
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed || _started) return;
            _started = true;
            Pulse();
            _lastLoopUtcTicks = DateTime.UtcNow.Ticks;
            _thread.Start();
        }

        AppLog.Info(
            $"Hang watchdog started timeoutMs={HangWatchdogPolicy.HangTimeoutMs} " +
            $"checkMs={HangWatchdogPolicy.CheckIntervalMs}");
    }

    /// <summary>Call from the UI message loop. A hang stops these pulses.</summary>
    public void Pulse()
    {
        Interlocked.Exchange(ref _lastBeatUtcTicks, DateTime.UtcNow.Ticks);
    }

    private void Loop()
    {
        while (!_disposed)
        {
            try
            {
                Thread.Sleep(HangWatchdogPolicy.CheckIntervalMs);
            }
            catch (ThreadInterruptedException)
            {
                return;
            }

            if (_disposed) return;

            var now = DateTime.UtcNow.Ticks;
            var lastBeat = Interlocked.Read(ref _lastBeatUtcTicks);
            var lastLoop = Interlocked.Read(ref _lastLoopUtcTicks);
            Interlocked.Exchange(ref _lastLoopUtcTicks, now);

            if (HangWatchdogPolicy.IsWatchdogLoopDelayed(lastLoop, now))
            {
                // Sleep/resume: the watchdog thread itself paused. Not a hang.
                Pulse();
                AppLog.Info("Hang watchdog: process resume gap — heartbeat reset");
                continue;
            }

            if (!HangWatchdogPolicy.ShouldRecover(lastBeat, lastLoop, now))
                continue;

            RecoverFromHang();
            return;
        }
    }

    private void RecoverFromHang()
    {
        if (Interlocked.Exchange(ref _recovering, 1) != 0)
            return;

        AppLog.Error("Hang watchdog: UI heartbeat stale — hiding Anchor windows and exiting this process");
        try { MarkHomeStartingAfterHang(); }
        catch { /* ignore */ }

        try { HideOwnWindows(); }
        catch (Exception ex) { AppLog.Error("Hang watchdog hide", ex); }

        try { Environment.Exit(0); }
        catch
        {
            try { Process.GetCurrentProcess().Kill(); }
            catch { /* ignore */ }
        }
    }

    /// <summary>
    /// Hide only windows owned by this process so a hung overlay/home cannot
    /// keep covering the desktop. Never enumerates other processes to kill them.
    /// </summary>
    private static void HideOwnWindows()
    {
        var selfPid = (uint)Environment.ProcessId;
        HideWindowsOfProcess(IntPtr.Zero, selfPid, children: false);

        try
        {
            var progman = NativeMethods.FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
                HideWindowsOfProcess(progman, selfPid, children: true);
        }
        catch (Exception ex)
        {
            AppLog.Error("Hang watchdog Progman hide", ex);
        }
    }

    private static void HideWindowsOfProcess(IntPtr parent, uint selfPid, bool children)
    {
        NativeMethods.EnumWindowsProc callback = (hwnd, _) =>
        {
            try
            {
                NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
                if (!HangWatchdogPolicy.MayActOnProcess((int)pid, (int)selfPid))
                    return true;
                if (!NativeMethods.IsWindow(hwnd))
                    return true;
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_HIDE);
            }
            catch
            {
                // Keep walking; never throw out of the enumerator.
            }

            return true;
        };

        if (children)
            NativeMethods.EnumChildWindows(parent, callback, IntPtr.Zero);
        else
            NativeMethods.EnumWindows(callback, IntPtr.Zero);

        GC.KeepAlive(callback);
    }

    private static void MarkHomeStartingAfterHang()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AnchorDesktop");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "home.starting"), DateTime.UtcNow.ToString("O"));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _thread.Interrupt(); }
        catch { /* ignore */ }
    }
}

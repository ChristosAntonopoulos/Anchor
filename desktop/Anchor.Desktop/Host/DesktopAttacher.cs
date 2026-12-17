namespace Anchor.Desktop.Host;

/// <summary>
/// Finds Progman/WorkerW and attaches a WPF hwnd as a desktop child above icons.
/// Supports raised (24H2) and classic hierarchies; never TopMost.
/// </summary>
internal sealed class DesktopAttacher
{
    public enum AttachMode
    {
        Auto,
        Progman,
        WorkerW,
        Bottom
    }

    public enum AttachResult
    {
        AttachedRaised,
        AttachedClassic,
        BottomWindow,
        Failed
    }

    public sealed record DesktopHost(IntPtr Progman, IntPtr DefView, IntPtr WallpaperWorker, bool Raised);

    public sealed record MonitorBounds(string DeviceName, int X, int Y, int Width, int Height, int WorkX, int WorkY, int WorkW, int WorkH, bool Primary);

    public DesktopHost? FindDesktopHost()
    {
        try
        {
            var progman = NativeMethods.FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return null;

            var ex = NativeMethods.GetWindowLongPtr(progman, NativeMethods.GWL_EXSTYLE).ToInt64();
            var raised = (ex & NativeMethods.WS_EX_NOREDIRECTIONBITMAP) != 0;

            NativeMethods.SendMessageTimeout(
                progman,
                NativeMethods.WM_SPAWN_WORKER,
                (IntPtr)0xD,
                (IntPtr)0x1,
                NativeMethods.SMTO_NORMAL,
                1000,
                out _);

            var defView = NativeMethods.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            IntPtr wallpaperWorker = IntPtr.Zero;

            if (defView == IntPtr.Zero)
            {
                // Classic: DefView lives under a top-level WorkerW sibling of Progman.
                NativeMethods.EnumWindows((top, _) =>
                {
                    var dv = NativeMethods.FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (dv != IntPtr.Zero)
                    {
                        defView = dv;
                        wallpaperWorker = NativeMethods.FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            else
            {
                wallpaperWorker = NativeMethods.FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            }

            if (defView == IntPtr.Zero)
                AppLog.Info("DesktopAttacher: SHELLDLL_DefView not found (icons may be hidden)");

            return new DesktopHost(progman, defView, wallpaperWorker, raised);
        }
        catch (Exception ex)
        {
            AppLog.Error("DesktopAttacher.FindDesktopHost", ex);
            return null;
        }
    }

    public AttachResult Attach(IntPtr hwnd, AttachMode mode, out IntPtr host)
    {
        host = IntPtr.Zero;
        try
        {
            ApplyNoActivateStyles(hwnd);

            if (mode == AttachMode.Bottom)
            {
                Detach(hwnd);
                PlaceBottom(hwnd);
                return AttachResult.BottomWindow;
            }

            var desk = FindDesktopHost();
            if (desk == null) return AttachResult.Failed;

            var useRaised = mode switch
            {
                AttachMode.Progman => true,
                AttachMode.WorkerW => false,
                _ => desk.Raised
            };

            if (useRaised || desk.Raised)
                return AttachRaised(hwnd, desk, out host) ? AttachResult.AttachedRaised : AttachResult.Failed;

            return AttachClassic(hwnd, desk, out host) ? AttachResult.AttachedClassic : AttachResult.Failed;
        }
        catch (Exception ex)
        {
            AppLog.Error("DesktopAttacher.Attach", ex);
            return AttachResult.Failed;
        }
    }

    private static bool AttachRaised(IntPtr hwnd, DesktopHost desk, out IntPtr host)
    {
        host = desk.Progman;
        // WS_CHILD + layered before SetParent (Microsoft / Lively note for 24H2).
        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
        style = (style & ~NativeMethods.WS_POPUP) | NativeMethods.WS_CHILD | NativeMethods.WS_CLIPSIBLINGS | NativeMethods.WS_CLIPCHILDREN;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE, (IntPtr)style);

        var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        ex |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        ex &= ~(NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_APPWINDOW);
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)ex);
        NativeMethods.SetLayeredWindowAttributes(hwnd, 0, 255, NativeMethods.LWA_ALPHA);

        NativeMethods.SetParent(hwnd, desk.Progman);

        // Z-order: just above DefView (icons), still under normal app windows.
        if (desk.DefView != IntPtr.Zero)
        {
            var prev = NativeMethods.GetWindow(desk.DefView, NativeMethods.GW_HWNDPREV);
            if (prev != IntPtr.Zero)
            {
                NativeMethods.SetWindowPos(
                    hwnd, prev, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
            else
            {
                NativeMethods.SetWindowPos(
                    hwnd, NativeMethods.HWND_TOP, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
        }
        else
        {
            NativeMethods.SetWindowPos(
                hwnd, NativeMethods.HWND_TOP, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }

        return true;
    }

    private static bool AttachClassic(IntPtr hwnd, DesktopHost desk, out IntPtr host)
    {
        // Parent = top-level that holds DefView (usually WorkerW), then HWND_TOP inside it.
        var iconHost = desk.DefView != IntPtr.Zero
            ? NativeMethods.GetParent(desk.DefView)
            : desk.WallpaperWorker;
        if (iconHost == IntPtr.Zero)
            iconHost = desk.Progman;
        host = iconHost;

        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
        style = (style & ~NativeMethods.WS_POPUP) | NativeMethods.WS_CHILD | NativeMethods.WS_CLIPSIBLINGS | NativeMethods.WS_CLIPCHILDREN;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE, (IntPtr)style);

        var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        ex |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        ex &= ~(NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_APPWINDOW | NativeMethods.WS_EX_LAYERED);
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)ex);

        NativeMethods.SetParent(hwnd, iconHost);
        NativeMethods.SetWindowPos(
            hwnd, NativeMethods.HWND_TOP, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        return true;
    }

    public void PlaceBottom(IntPtr hwnd)
    {
        ApplyNoActivateStyles(hwnd);
        // Ensure top-level popup for F1.
        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
        style = (style & ~NativeMethods.WS_CHILD) | NativeMethods.WS_POPUP | NativeMethods.WS_CLIPCHILDREN | NativeMethods.WS_CLIPSIBLINGS;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE, (IntPtr)style);

        NativeMethods.SetWindowPos(
            hwnd, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    public void Detach(IntPtr hwnd)
    {
        try
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return;
            var parent = NativeMethods.GetParent(hwnd);
            if (parent != IntPtr.Zero)
                NativeMethods.SetParent(hwnd, IntPtr.Zero);

            var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
            style = (style & ~NativeMethods.WS_CHILD) | NativeMethods.WS_POPUP;
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE, (IntPtr)style);
            ApplyNoActivateStyles(hwnd);
        }
        catch (Exception ex)
        {
            AppLog.Error("DesktopAttacher.Detach", ex);
        }
    }

    public static void ApplyNoActivateStyles(IntPtr hwnd)
    {
        var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        ex |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        ex &= ~(NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_APPWINDOW);
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)ex);
    }

    public bool Verify(IntPtr hwnd, IntPtr expectedHost, bool bottomMode, IntPtr defView)
    {
        try
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return false;
            if (!NativeMethods.IsWindowVisible(hwnd))
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOWNOACTIVATE);
                if (!NativeMethods.IsWindowVisible(hwnd)) return false;
            }

            if (bottomMode)
            {
                // Bottom mode: just ensure visible and not TopMost.
                var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
                if ((ex & NativeMethods.WS_EX_TOPMOST) != 0)
                {
                    NativeMethods.SetWindowPos(
                        hwnd, NativeMethods.HWND_NOTOPMOST, 0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                    PlaceBottom(hwnd);
                }
                return true;
            }

            if (expectedHost == IntPtr.Zero || !NativeMethods.IsWindow(expectedHost))
                return false;
            if (NativeMethods.GetParent(hwnd) != expectedHost)
                return false;

            // Z-order: walking GW_HWNDPREV from DefView should reach hwnd.
            if (defView != IntPtr.Zero && NativeMethods.IsWindow(defView))
            {
                var walk = NativeMethods.GetWindow(defView, NativeMethods.GW_HWNDPREV);
                var hops = 0;
                var found = false;
                while (walk != IntPtr.Zero && hops < 32)
                {
                    if (walk == hwnd) { found = true; break; }
                    walk = NativeMethods.GetWindow(walk, NativeMethods.GW_HWNDPREV);
                    hops++;
                }
                if (!found)
                {
                    // Fix once: place just above DefView.
                    var prev = NativeMethods.GetWindow(defView, NativeMethods.GW_HWNDPREV);
                    if (prev != IntPtr.Zero && prev != hwnd)
                    {
                        NativeMethods.SetWindowPos(
                            hwnd, prev, 0, 0, 0, 0,
                            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                    }
                    else
                    {
                        NativeMethods.SetWindowPos(
                            hwnd, NativeMethods.HWND_TOP, 0, 0, 0, 0,
                            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                    }
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("DesktopAttacher.Verify", ex);
            return false;
        }
    }

    public void PositionOnMonitor(IntPtr hwnd, IntPtr parent, MonitorBounds monitor)
    {
        try
        {
            int x = monitor.X, y = monitor.Y, w = monitor.Width, h = monitor.Height;
            if (parent != IntPtr.Zero && NativeMethods.IsWindow(parent))
            {
                var pt = new NativeMethods.POINT(monitor.X, monitor.Y);
                NativeMethods.ScreenToClient(parent, ref pt);
                x = pt.X;
                y = pt.Y;
            }

            NativeMethods.SetWindowPos(
                hwnd, IntPtr.Zero, x, y, w, h,
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }
        catch (Exception ex)
        {
            AppLog.Error("DesktopAttacher.PositionOnMonitor", ex);
        }
    }

    public static List<MonitorBounds> EnumerateMonitors()
    {
        var list = new List<MonitorBounds>();
        try
        {
            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref NativeMethods.RECT _, IntPtr __) =>
            {
                var info = new NativeMethods.MONITORINFOEX { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFOEX>() };
                if (NativeMethods.GetMonitorInfo(hMon, ref info))
                {
                    var primary = (info.dwFlags & 1) != 0;
                    list.Add(new MonitorBounds(
                        info.szDevice ?? "",
                        info.rcMonitor.Left, info.rcMonitor.Top,
                        info.rcMonitor.Width, info.rcMonitor.Height,
                        info.rcWork.Left, info.rcWork.Top,
                        info.rcWork.Width, info.rcWork.Height,
                        primary));
                }
                return true;
            }, IntPtr.Zero);
        }
        catch (Exception ex)
        {
            AppLog.Error("DesktopAttacher.EnumerateMonitors", ex);
        }

        if (list.Count == 0)
        {
            var screen = System.Windows.Forms.Screen.PrimaryScreen?.Bounds
                ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
            var work = System.Windows.Forms.Screen.PrimaryScreen?.WorkingArea ?? screen;
            list.Add(new MonitorBounds(
                "\\\\.\\DISPLAY1",
                screen.X, screen.Y, screen.Width, screen.Height,
                work.X, work.Y, work.Width, work.Height,
                true));
        }

        return list;
    }
}

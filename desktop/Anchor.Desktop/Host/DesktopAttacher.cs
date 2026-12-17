namespace Anchor.Desktop.Host;

/// <summary>
/// Finds Progman/WorkerW and places the home hwnd as a desktop layer above icons.
/// Raised Win11 24H2+/26H2: top-level WS_POPUP at HWND_BOTTOM (never WS_CHILD+WS_EX_LAYERED into Progman).
/// Classic: child of WorkerW/icon host. Never TopMost.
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
                LogAttach("bottom", raised: false, hwnd, host: IntPtr.Zero, null);
                return AttachResult.BottomWindow;
            }

            var desk = FindDesktopHost();
            if (desk == null) return AttachResult.Failed;

            // Forced workerw: classic path even on raised hosts (escape hatch).
            // Forced progman / auto+raised: never SetParent WS_CHILD+LAYERED into Progman.
            var useRaised = mode switch
            {
                AttachMode.Progman => true,
                AttachMode.WorkerW => false,
                _ => desk.Raised
            };

            if (useRaised)
            {
                if (!AttachRaisedBottom(hwnd, desk, out host))
                    return AttachResult.Failed;
                LogAttach("raised-bottom", desk.Raised, hwnd, host, desk);
                return AttachResult.AttachedRaised;
            }

            if (!AttachClassic(hwnd, desk, out host))
                return AttachResult.Failed;
            LogAttach("classic-workerw", desk.Raised, hwnd, host, desk);
            return AttachResult.AttachedClassic;
        }
        catch (Exception ex)
        {
            AppLog.Error("DesktopAttacher.Attach", ex);
            return AttachResult.Failed;
        }
    }

    /// <summary>
    /// Win11 24H2+/26H2 raised Progman: keep WPF as a top-level WS_POPUP.
    /// Do NOT SetParent as WS_CHILD+WS_EX_LAYERED into Progman — that breaks WPF compositing
    /// while covering DefView (blank home). Pin HWND_BOTTOM; optionally own to Progman via
    /// GWLP_HWNDPARENT (no WS_CHILD) so Win+D lands on home without SetParent.
    /// </summary>
    private static bool AttachRaisedBottom(IntPtr hwnd, DesktopHost desk, out IntPtr host)
    {
        host = desk.Progman;

        // Ensure top-level popup — never WS_CHILD into raised Progman.
        if (NativeMethods.GetParent(hwnd) != IntPtr.Zero)
            NativeMethods.SetParent(hwnd, IntPtr.Zero);

        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
        style = (style & ~NativeMethods.WS_CHILD) | NativeMethods.WS_POPUP
                | NativeMethods.WS_CLIPCHILDREN | NativeMethods.WS_CLIPSIBLINGS;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE, (IntPtr)style);

        var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        ex |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        ex &= ~(NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_APPWINDOW | NativeMethods.WS_EX_LAYERED);
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)ex);

        // Owner link (not child parenting) — helps Win+D keep us with the desktop.
        try
        {
            NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWLP_HWNDPARENT, desk.Progman);
        }
        catch (Exception exOwner)
        {
            AppLog.Error("DesktopAttacher.GWLP_HWNDPARENT", exOwner);
        }

        NativeMethods.SetWindowPos(
            hwnd, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW
            | NativeMethods.SWP_FRAMECHANGED);

        NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOWNOACTIVATE);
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
        // Ensure top-level popup for F1 / raised-bottom.
        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE).ToInt64();
        style = (style & ~NativeMethods.WS_CHILD) | NativeMethods.WS_POPUP | NativeMethods.WS_CLIPCHILDREN | NativeMethods.WS_CLIPSIBLINGS;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE, (IntPtr)style);

        var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        ex &= ~NativeMethods.WS_EX_LAYERED;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)ex);

        NativeMethods.SetWindowPos(
            hwnd, NativeMethods.HWND_BOTTOM, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOWNOACTIVATE);
    }

    public void Detach(IntPtr hwnd)
    {
        try
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return;
            var parent = NativeMethods.GetParent(hwnd);
            if (parent != IntPtr.Zero)
                NativeMethods.SetParent(hwnd, IntPtr.Zero);

            // Clear owner link if we set GWLP_HWNDPARENT to Progman.
            try
            {
                NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWLP_HWNDPARENT, IntPtr.Zero);
            }
            catch { /* ignore */ }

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
                // Survive Win+D / Show Desktop: re-show at HWND_BOTTOM.
                NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOWNOACTIVATE);
                if (bottomMode)
                    PlaceBottom(hwnd);
                if (!NativeMethods.IsWindowVisible(hwnd)) return false;
            }

            if (bottomMode)
            {
                // Bottom / raised-bottom: visible, not TopMost, pinned to HWND_BOTTOM.
                var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
                if ((ex & NativeMethods.WS_EX_TOPMOST) != 0)
                {
                    NativeMethods.SetWindowPos(
                        hwnd, NativeMethods.HWND_NOTOPMOST, 0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                }

                PlaceBottom(hwnd);

                // Keep owner link to Progman when host is known (raised path).
                if (expectedHost != IntPtr.Zero && NativeMethods.IsWindow(expectedHost))
                {
                    try
                    {
                        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWLP_HWNDPARENT, expectedHost);
                    }
                    catch { /* ignore */ }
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

    /// <summary>Position to the monitor work area so the pin dock sits above the taskbar.</summary>
    public void PositionOnWorkArea(IntPtr hwnd, IntPtr parent, MonitorBounds monitor)
    {
        try
        {
            int x = monitor.WorkX, y = monitor.WorkY, w = monitor.WorkW, h = monitor.WorkH;
            if (w <= 0 || h <= 0)
            {
                x = monitor.X;
                y = monitor.Y;
                w = monitor.Width;
                h = monitor.Height;
            }

            if (parent != IntPtr.Zero && NativeMethods.IsWindow(parent) && NativeMethods.GetParent(hwnd) == parent)
            {
                var pt = new NativeMethods.POINT(x, y);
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
            AppLog.Error("DesktopAttacher.PositionOnWorkArea", ex);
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

    private static void LogAttach(string strategy, bool raised, IntPtr hwnd, IntPtr host, DesktopHost? desk)
    {
        AppLog.Info(
            $"DesktopAttacher attach strategy={strategy} osBuild={NativeMethods.GetOsBuildString()} " +
            $"raised={raised} hwnd=0x{hwnd.ToInt64():X} host=0x{host.ToInt64():X} " +
            $"progman=0x{(desk?.Progman.ToInt64() ?? 0):X} defView=0x{(desk?.DefView.ToInt64() ?? 0):X}");
    }
}

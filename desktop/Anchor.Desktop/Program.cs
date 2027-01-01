using System.Threading;
using System.Windows;
using Anchor.Desktop;

internal static class Program
{
    private const string MutexName = "Global\\Anchor.Desktop.SingleInstance";

    /// <summary>Set when argv contains --no-home (tray-only kill switch).</summary>
    public static bool NoHome { get; private set; }

    /// <summary>Set when argv contains --safe (tray-only safe-mode start).</summary>
    public static bool SafeCli { get; private set; }

    /// <summary>Set when Shift is held at launch (tray-only safe-mode start).</summary>
    public static bool ShiftHeldAtStart { get; private set; }

    /// <summary>--safe or Shift: safe-mode. No home layer, routine reminder balloons, focus timer, or launcher.</summary>
    public static bool SafeMode { get; private set; }

    /// <summary>--no-home, --safe, or Shift: do not auto-show the home layer.</summary>
    public static bool TrayOnlyStart { get; private set; }

    /// <summary>Why this process started tray-only, or empty when home may attach.</summary>
    public static string TrayOnlyStartReason { get; private set; } = "";

    [STAThread]
    private static void Main(string[] args)
    {
        NoHome = PcSafety.HasNoHomeCli(args);
        SafeCli = PcSafety.HasSafeCli(args);
        ShiftHeldAtStart = IsShiftHeldAtStart();
        SafeMode = SafeCli || ShiftHeldAtStart;
        TrayOnlyStart = PcSafety.ShouldStartTrayOnly(NoHome, SafeCli, ShiftHeldAtStart);
        TrayOnlyStartReason = PcSafety.TrayOnlyStartReason(NoHome, SafeCli, ShiftHeldAtStart);

        using var mutex = new Mutex(true, MutexName, out var created);
        if (!created)
        {
            System.Windows.Forms.MessageBox.Show(
                "Anchor Desktop is already running (tray).",
                "Anchor Desktop",
                System.Windows.Forms.MessageBoxButtons.OK,
                System.Windows.Forms.MessageBoxIcon.Information);
            return;
        }

        // Apply a staged newer zip only at the beginning of a normal start,
        // before the tray or home layer attaches. Safe mode never applies.
        if (StagedUpdatePolicy.MayCheckDownloadOrApply(SafeCli, ShiftHeldAtStart))
        {
            try
            {
                var apply = StagedUpdateApplier.TryApplyAtStart(args);
                if (apply == StagedUpdateApplier.StartApplyResult.ExitForHelper)
                    return;
            }
            catch (Exception ex)
            {
                AppLog.Error("staged update apply at start", ex);
            }
        }

        // CatchException + log-only handlers: never show the WinForms crash dialog.
        System.Windows.Forms.Application.SetUnhandledExceptionMode(
            System.Windows.Forms.UnhandledExceptionMode.CatchException);
        System.Windows.Forms.Application.ThreadException += (_, e) =>
        {
            AppLog.Error("Application.ThreadException", e.Exception);
            // Intentionally no MessageBox — stay in tray and keep polling.
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            AppLog.Error(
                "AppDomain.UnhandledException",
                e.ExceptionObject as Exception ?? new Exception(e.ExceptionObject?.ToString() ?? "unknown"));
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            AppLog.Error("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };

        // WPF dispatcher + WinForms tray coexist in one process.
        var wpfApp = new System.Windows.Application
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };
        wpfApp.DispatcherUnhandledException += (_, e) =>
        {
            AppLog.Error("DispatcherUnhandledException", e.Exception);
            e.Handled = true;
        };

        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            System.Windows.Forms.Application.Run(new TrayAppContext());
        }
        catch (Exception ex)
        {
            AppLog.Error("Application.Run fatal", ex);
            // No crash dialog — process exits quietly after logging.
        }
        finally
        {
            try { wpfApp.Shutdown(); }
            catch { /* ignore */ }
        }
    }

    /// <summary>
    /// One GetAsyncKeyState sample at process start. Not a hook; other input is not captured.
    /// </summary>
    private static bool IsShiftHeldAtStart()
    {
        try
        {
            return PcSafety.IsShiftKeyStateDown(NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT))
                || PcSafety.IsShiftKeyStateDown(NativeMethods.GetAsyncKeyState(NativeMethods.VK_LSHIFT))
                || PcSafety.IsShiftKeyStateDown(NativeMethods.GetAsyncKeyState(NativeMethods.VK_RSHIFT));
        }
        catch
        {
            return false;
        }
    }
}

using System.Threading;
using Anchor.Desktop;

internal static class Program
{
    private const string MutexName = "Global\\Anchor.Desktop.SingleInstance";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, MutexName, out var created);
        if (!created)
        {
            MessageBox.Show(
                "Anchor Desktop is already running (tray).",
                "Anchor Desktop",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        // CatchException + log-only handlers: never show the WinForms crash dialog.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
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

        ApplicationConfiguration.Initialize();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            Application.Run(new TrayAppContext());
        }
        catch (Exception ex)
        {
            AppLog.Error("Application.Run fatal", ex);
            // No crash dialog — process exits quietly after logging.
        }
    }
}

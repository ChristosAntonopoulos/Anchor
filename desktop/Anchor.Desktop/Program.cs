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

        ApplicationConfiguration.Initialize();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TrayAppContext());
    }
}

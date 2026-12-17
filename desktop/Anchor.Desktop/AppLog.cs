namespace Anchor.Desktop;

/// <summary>Silent file logger under LocalAppData. Never shows UI.</summary>
internal static class AppLog
{
    private static readonly object Gate = new();
    private static string LogPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AnchorDesktop",
            "desktop.log");

    public static void Info(string message) => Write("INFO", message, null);

    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        try
        {
            var dir = Path.GetDirectoryName(LogPath)!;
            Directory.CreateDirectory(dir);
            var line = $"{DateTime.UtcNow:O} [{level}] {message}";
            if (ex != null)
                line += $"{Environment.NewLine}{ex}";
            lock (Gate)
            {
                File.AppendAllText(LogPath, line + Environment.NewLine);
            }
        }
        catch
        {
            // Never throw from logging.
        }
    }
}

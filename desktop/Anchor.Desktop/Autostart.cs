using Microsoft.Win32;

namespace Anchor.Desktop;

internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "AnchorDesktop";

    private static string? CurrentExeQuoted()
    {
        // ProcessPath is the real apphost path even under single-file extract.
        var exe = Environment.ProcessPath ?? Application.ExecutablePath;
        if (string.IsNullOrWhiteSpace(exe)) return null;
        return $"\"{exe}\"";
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKey, true);
            if (key == null) return;
            if (enabled)
            {
                var quoted = CurrentExeQuoted();
                if (quoted == null) return;
                key.SetValue(ValueName, quoted);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Non-fatal on locked registries.
        }
    }

    /// <summary>
    /// If HKCU Run\AnchorDesktop already exists, rewrite it to this process's current exe path.
    /// Fixes installs stuck on an old Downloads unzip path after the binary moves.
    /// </summary>
    public static void RewriteExistingPath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key == null) return;
            if (key.GetValue(ValueName) == null) return;
            var quoted = CurrentExeQuoted();
            if (quoted == null) return;
            key.SetValue(ValueName, quoted);
        }
        catch
        {
            // Non-fatal on locked registries.
        }
    }
}

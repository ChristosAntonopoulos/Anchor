using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Anchor.Desktop.Launcher;

/// <summary>Resolve and launch pins unelevated (asInvoker / Explorer ShellExecute when elevated).</summary>
internal static class AppLauncher
{
    public static string? ResolveChromePath()
    {
        try
        {
            foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
            {
                using var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\chrome.exe");
                var path = key?.GetValue(null) as string;
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                    return path;
            }

            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Google", "Chrome", "Application", "chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google", "Chrome", "Application", "chrome.exe")
            };
            foreach (var c in candidates)
            {
                if (File.Exists(c)) return c;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("ResolveChromePath", ex);
        }
        return null;
    }

    public static string Expand(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        return Environment.ExpandEnvironmentVariables(path.Trim());
    }

    public static (string? Path, bool Missing) ResolveTarget(PinDto pin)
    {
        var target = Expand(pin.Target ?? "");
        if (string.Equals(pin.Id, "chrome", StringComparison.OrdinalIgnoreCase)
            || string.Equals(target, "chrome", StringComparison.OrdinalIgnoreCase))
        {
            var chrome = ResolveChromePath();
            return chrome == null ? (null, true) : (chrome, false);
        }

        if (string.Equals(pin.Kind, "uwp", StringComparison.OrdinalIgnoreCase)
            || string.Equals(pin.Kind, "url", StringComparison.OrdinalIgnoreCase)
            || string.Equals(pin.Kind, "command", StringComparison.OrdinalIgnoreCase))
        {
            return (target, string.IsNullOrWhiteSpace(target));
        }

        if (string.IsNullOrWhiteSpace(target))
            return (null, true);

        if (File.Exists(target) || Directory.Exists(target))
            return (target, false);

        return (target, true);
    }

    public static bool Launch(PinDto pin, out string? error)
    {
        error = null;
        try
        {
            var (resolved, missing) = ResolveTarget(pin);
            if (missing || string.IsNullOrWhiteSpace(resolved))
            {
                error = $"{pin.Label} not found";
                return false;
            }

            if (string.Equals(pin.Kind, "uwp", StringComparison.OrdinalIgnoreCase))
            {
                return LaunchShell($"shell:AppsFolder\\{resolved}", null, null, out error);
            }

            if (IsElevated())
                return LaunchViaExplorer(resolved!, pin.Args, pin.WorkingDir, out error);

            return LaunchShell(resolved!, pin.Args, pin.WorkingDir, out error);
        }
        catch (Exception ex)
        {
            AppLog.Error($"AppLauncher.Launch {pin.Id}", ex);
            error = "Launch failed";
            return false;
        }
    }

    private static bool LaunchShell(string file, string? args, string? workDir, out string? error)
    {
        error = null;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = file,
                UseShellExecute = true,
                WorkingDirectory = string.IsNullOrWhiteSpace(workDir)
                    ? (Directory.Exists(Path.GetDirectoryName(file) ?? "") ? Path.GetDirectoryName(file)! : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
                    : Expand(workDir!)
            };
            if (!string.IsNullOrWhiteSpace(args))
                psi.Arguments = args;
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("LaunchShell", ex);
            error = "Launch failed";
            return false;
        }
    }

    /// <summary>De-elevate via Explorer IShellDispatch2.ShellExecute when we somehow run elevated.</summary>
    private static bool LaunchViaExplorer(string file, string? args, string? workDir, out string? error)
    {
        error = null;
        try
        {
            var shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null)
                return LaunchShell(file, args, workDir, out error);

            var shell = Activator.CreateInstance(shellType);
            if (shell == null)
                return LaunchShell(file, args, workDir, out error);

            shellType.InvokeMember(
                "ShellExecute",
                System.Reflection.BindingFlags.InvokeMethod,
                null,
                shell,
                new object?[] { file, args ?? "", workDir ?? "", "", 1 });
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("LaunchViaExplorer", ex);
            return LaunchShell(file, args, workDir, out error);
        }
    }

    public static bool IsElevated()
    {
        try
        {
            using var proc = Process.GetCurrentProcess();
            if (!NativeMethods.OpenProcessToken(proc.Handle, NativeMethods.TOKEN_QUERY, out var token))
                return false;
            try
            {
                var size = Marshal.SizeOf<TOKEN_ELEVATION>();
                var ptr = Marshal.AllocHGlobal(size);
                try
                {
                    if (!NativeMethods.GetTokenInformation(token, NativeMethods.TokenElevation, ptr, size, out _))
                        return false;
                    var elev = Marshal.PtrToStructure<TOKEN_ELEVATION>(ptr);
                    return elev.TokenIsElevated != 0;
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            finally
            {
                NativeMethods.CloseHandle(token);
            }
        }
        catch
        {
            return false;
        }
    }

    public static string? GetProcessImagePath(int pid)
    {
        try
        {
            using var proc = Process.GetProcessById(pid);
            var sb = new StringBuilder(1024);
            var size = sb.Capacity;
            if (NativeMethods.QueryFullProcessImageName(proc.Handle, 0, sb, ref size))
                return sb.ToString();
            return proc.MainModule?.FileName;
        }
        catch (Exception ex)
        {
            AppLog.Error("GetProcessImagePath", ex);
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_ELEVATION
    {
        public int TokenIsElevated;
    }
}

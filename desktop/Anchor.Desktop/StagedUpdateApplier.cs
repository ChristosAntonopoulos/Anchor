using System.Diagnostics;

namespace Anchor.Desktop;

/// <summary>
/// Apply a staged newer zip only at the beginning of the next normal start,
/// before the home layer attaches. Never replaces files while a session is
/// running. Never kills other user processes. Safe mode never applies.
/// </summary>
internal static class StagedUpdateApplier
{
    public enum StartApplyResult
    {
        Continue,
        ExitForHelper
    }

    /// <summary>
    /// Apply staged files at the beginning of start. ExitForHelper means a
    /// helper is waiting for this PID, then copies and starts Anchor Desktop.
    /// </summary>
    public static StartApplyResult TryApplyAtStart(string[]? args)
    {
        try
        {
            if (!StagedUpdateService.TryReadRunningVersion(out var runningVersion))
            {
                AppLog.Info("Staged update apply skip: running build is unversioned");
                return StartApplyResult.Continue;
            }

            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var zipPath = StagedUpdatePolicy.StagedZipPath(localAppData);
            var metaPath = StagedUpdatePolicy.StagedMetaPath(localAppData);
            if (!File.Exists(zipPath) || !File.Exists(metaPath))
                return StartApplyResult.Continue;

            if (!StagedUpdatePolicy.TryReadStagedMeta(File.ReadAllText(metaPath), out var stagedCode, out _))
            {
                AppLog.Info("Staged update apply skip: staged metadata unreadable");
                return StartApplyResult.Continue;
            }

            if (!StagedUpdatePolicy.ShouldKeepStaged(stagedCode, runningVersion))
            {
                ClearStaging(localAppData);
                return StartApplyResult.Continue;
            }

            if (!StagedUpdatePolicy.TryVerifyZipFile(zipPath, out var verifyError))
            {
                AppLog.Info($"Staged update apply skip: {verifyError}");
                return StartApplyResult.Continue;
            }

            var extractDir = StagedUpdatePolicy.ExtractDir(localAppData);
            if (!StagedUpdatePolicy.TryExtractAllowlisted(zipPath, extractDir, out var extractError))
            {
                AppLog.Info($"Staged update extract failed: {extractError}");
                return StartApplyResult.Continue;
            }

            if (!TryResolveInstall(out var installDir, out var exePath))
            {
                AppLog.Info("Staged update apply skip: install path unavailable");
                return StartApplyResult.Continue;
            }

            // Never copy over the running install. Helper waits for this PID,
            // copies from LocalAppData extract, then starts Anchor Desktop.
            if (!TryStartReplaceHelper(installDir, extractDir, exePath, localAppData, args))
            {
                AppLog.Info("Staged update helper did not start; keeping current install");
                return StartApplyResult.Continue;
            }

            AppLog.Info("Staged update helper started; exiting so the next start can load updated files");
            return StartApplyResult.ExitForHelper;
        }
        catch (Exception ex)
        {
            AppLog.Error("StagedUpdateApplier.TryApplyAtStart", ex);
            return StartApplyResult.Continue;
        }
    }

    private static bool TryResolveInstall(out string installDir, out string exePath)
    {
        installDir = "";
        exePath = "";
        var processPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(processPath) || !File.Exists(processPath))
            return false;

        var dir = Path.GetDirectoryName(processPath);
        if (string.IsNullOrWhiteSpace(dir))
            return false;

        installDir = dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        exePath = processPath;
        return true;
    }

    private static bool TryStartReplaceHelper(
        string installDir,
        string extractDir,
        string exePath,
        string localAppData,
        string[]? args)
    {
        try
        {
            var updatesDir = StagedUpdatePolicy.UpdatesDir(localAppData);
            Directory.CreateDirectory(updatesDir);
            var scriptPath = Path.Combine(updatesDir, StagedUpdatePolicy.HelperScriptFileName);
            var pid = Environment.ProcessId;
            File.WriteAllText(
                scriptPath,
                StagedUpdatePolicy.BuildHelperScript(pid, installDir, extractDir, exePath, localAppData, args)
                    .Replace("\n", "\r\n", StringComparison.Ordinal));

            var cmd = ResolveCmdExe();
            if (string.IsNullOrWhiteSpace(cmd))
                return false;

            // CreateProcess cannot run a .cmd with UseShellExecute=false.
            var start = new ProcessStartInfo
            {
                FileName = cmd,
                Arguments = StagedUpdatePolicy.HelperLaunchArguments(scriptPath),
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = updatesDir
            };
            return Process.Start(start) != null;
        }
        catch (Exception ex)
        {
            AppLog.Error("StagedUpdateApplier.TryStartReplaceHelper", ex);
            return false;
        }
    }

    private static string? ResolveCmdExe()
    {
        var comspec = Environment.GetEnvironmentVariable("ComSpec");
        if (!string.IsNullOrWhiteSpace(comspec) && File.Exists(comspec))
            return comspec;

        var systemCmd = Path.Combine(Environment.SystemDirectory, StagedUpdatePolicy.HelperCmdExeName);
        return File.Exists(systemCmd) ? systemCmd : StagedUpdatePolicy.HelperCmdExeName;
    }

    private static void ClearStaging(string localAppData)
    {
        try
        {
            var zip = StagedUpdatePolicy.StagedZipPath(localAppData);
            var meta = StagedUpdatePolicy.StagedMetaPath(localAppData);
            if (File.Exists(zip)) File.Delete(zip);
            if (File.Exists(meta)) File.Delete(meta);
        }
        catch (Exception ex)
        {
            AppLog.Error("StagedUpdateApplier.ClearStaging", ex);
        }
    }
}

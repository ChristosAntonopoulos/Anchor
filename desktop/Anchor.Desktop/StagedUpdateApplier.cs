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

            var installDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            // Never copy over the running install. Helper waits for this PID,
            // copies from LocalAppData extract, then starts Anchor Desktop.
            if (!TryStartReplaceHelper(installDir, extractDir, localAppData, args))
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

    private static bool TryStartReplaceHelper(string installDir, string extractDir, string localAppData, string[]? args)
    {
        try
        {
            var updatesDir = StagedUpdatePolicy.UpdatesDir(localAppData);
            Directory.CreateDirectory(updatesDir);
            var scriptPath = Path.Combine(updatesDir, "apply-staged-update.cmd");
            var exePath = Path.Combine(installDir, StagedUpdatePolicy.ExeFileName);
            var pid = Environment.ProcessId;
            File.WriteAllText(
                scriptPath,
                BuildHelperScript(pid, installDir, extractDir, exePath, localAppData, args)
                    .Replace("\n", "\r\n", StringComparison.Ordinal));

            var start = new ProcessStartInfo
            {
                FileName = scriptPath,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = updatesDir
            };
            Process.Start(start);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("StagedUpdateApplier.TryStartReplaceHelper", ex);
            return false;
        }
    }

    internal static string BuildHelperScript(
        int pid,
        string installDir,
        string extractDir,
        string exePath,
        string localAppData,
        string[]? args)
    {
        var argTail = "";
        if (args != null)
        {
            foreach (var arg in args)
            {
                if (string.IsNullOrWhiteSpace(arg)) continue;
                argTail += " " + QuoteCmd(arg);
            }
        }

        var zipPath = StagedUpdatePolicy.StagedZipPath(localAppData);
        var metaPath = StagedUpdatePolicy.StagedMetaPath(localAppData);

        // Wait for this Anchor Desktop PID only. Never taskkill other processes.
        return $"""
            @echo off
            setlocal
            set "PID={pid}"
            :wait
            tasklist /FI "PID eq %PID%" /NH | find "%PID%" >nul
            if not errorlevel 1 (
              ping -n 2 127.0.0.1 >nul
              goto wait
            )
            if exist {QuoteCmd(Path.Combine(extractDir, StagedUpdatePolicy.ExeFileName))} copy /Y {QuoteCmd(Path.Combine(extractDir, StagedUpdatePolicy.ExeFileName))} {QuoteCmd(Path.Combine(installDir, StagedUpdatePolicy.ExeFileName))} >nul
            if exist {QuoteCmd(Path.Combine(extractDir, StagedUpdatePolicy.AppSettingsFileName))} copy /Y {QuoteCmd(Path.Combine(extractDir, StagedUpdatePolicy.AppSettingsFileName))} {QuoteCmd(Path.Combine(installDir, StagedUpdatePolicy.AppSettingsFileName))} >nul
            if exist {QuoteCmd(Path.Combine(extractDir, StagedUpdatePolicy.InstallTxtFileName))} copy /Y {QuoteCmd(Path.Combine(extractDir, StagedUpdatePolicy.InstallTxtFileName))} {QuoteCmd(Path.Combine(installDir, StagedUpdatePolicy.InstallTxtFileName))} >nul
            if exist {QuoteCmd(Path.Combine(installDir, StagedUpdatePolicy.ConfigFileName))} del /F /Q {QuoteCmd(Path.Combine(installDir, StagedUpdatePolicy.ConfigFileName))} >nul
            if exist {QuoteCmd(zipPath)} del /F /Q {QuoteCmd(zipPath)} >nul
            if exist {QuoteCmd(metaPath)} del /F /Q {QuoteCmd(metaPath)} >nul
            if exist {QuoteCmd(exePath)} start "" {QuoteCmd(exePath)}{argTail}
            del /F /Q "%~f0" >nul
            """;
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

    private static string QuoteCmd(string value)
        => "\"" + value.Replace("\"", "\"\"") + "\"";
}

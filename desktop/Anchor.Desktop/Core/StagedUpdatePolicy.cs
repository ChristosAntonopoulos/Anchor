using System.IO.Compression;
using System.Text.Json;

namespace Anchor.Desktop;

/// <summary>
/// UI-free staged desktop auto-update rules. Interval comes only from
/// GET /api/desktop/shell-config updateCheckMin. Release metadata comes from
/// GET /api/desktop/release. Downloads stage under LocalAppData and never
/// replace the running install. Apply happens only at the next normal start.
/// Safe mode never checks, downloads, or applies. Never locks or overlays.
/// </summary>
internal static class StagedUpdatePolicy
{
    public const string ShellConfigPath = "desktop/shell-config";
    public const string ReleasePath = "desktop/release";
    public const string DefaultDownloadPath = "desktop/release/download";
    public const string DataDirName = "AnchorDesktop";
    public const string UpdatesDirName = "updates";
    public const string StagedZipFileName = "staged.zip";
    public const string StagedMetaFileName = "staged.json";
    public const string ExtractDirName = "extract";
    public const string ConfigFileName = "config.json";
    public const string ExeFileName = "Anchor.Desktop.exe";
    public const string AppSettingsFileName = "appsettings.json";
    public const string InstallTxtFileName = "INSTALL.txt";
    public const string HelperScriptFileName = "apply-staged-update.cmd";
    public const string HelperCmdExeName = "cmd.exe";
    public const string RunningImageName = "Anchor.Desktop.exe";
    public const string BalloonTitle = "Anchor Desktop";
    public const string BalloonText = "Anchor Desktop update ready";
    public const int BalloonTimeoutMs = 8_000;
    public const long MaxZipBytes = 262_144_000;
    public const int DownloadTimeoutSeconds = 120;
    public const string Unversioned = "0.0.0";

    /// <summary>API default when the backend serves shell-config. Desktop never invents this.</summary>
    public const int ApiDefaultUpdateCheckMin = 60;

    public const bool ReplaceWhileRunning = false;
    public const bool RestartMidSession = false;
    public const bool ApplyOnlyAtNextStart = true;
    public const bool KillOtherUserProcesses = false;
    public const bool WriteSecretsToInstallFolder = false;
    public const bool AllowModal = false;
    public const bool AllowTopmost = false;
    public const bool AllowFullscreen = false;
    public const bool AllowOverlay = false;
    public const bool AllowLock = false;
    public const bool AllowKeyboardHook = false;
    public const bool AllowMouseHook = false;

    public static readonly string[] AllowedZipFileNames =
    [
        ExeFileName,
        AppSettingsFileName,
        InstallTxtFileName
    ];

    public static bool IsSafeMode(bool safeCli, bool shiftHeldAtStart)
        => safeCli || shiftHeldAtStart;

    /// <summary>
    /// Safe-mode (Shift or --safe) skips check, download, and apply.
    /// --no-home still allows staged updates.
    /// </summary>
    public static bool MayCheckDownloadOrApply(bool safeCli, bool shiftHeldAtStart)
        => !IsSafeMode(safeCli, shiftHeldAtStart);

    /// <summary>
    /// Read updateCheckMin from a successful shell-config payload.
    /// Unreachable, missing, or not positive: do not invent an interval.
    /// </summary>
    public static bool TryReadUpdateCheckMin(JsonElement? config, bool configOk, out int minutes)
    {
        minutes = 0;
        if (!configOk || config is not { } root || !JsonUtil.IsObject(root))
            return false;
        if (!JsonUtil.TryInt(root, "updateCheckMin", out var value) || value <= 0)
            return false;
        minutes = value;
        return true;
    }

    public static bool ShouldCheckOrPoll(bool safeCli, bool shiftHeldAtStart, bool configOk, int? updateCheckMin)
    {
        if (!MayCheckDownloadOrApply(safeCli, shiftHeldAtStart)) return false;
        if (!configOk) return false;
        if (updateCheckMin is not > 0) return false;
        return true;
    }

    /// <summary>WinForms timer interval. Caller must already have a positive updateCheckMin.</summary>
    public static int PollIntervalMs(int updateCheckMin)
    {
        if (updateCheckMin <= 0) return 0;
        var maxMinutes = int.MaxValue / 60_000;
        var minutes = Math.Min(updateCheckMin, maxMinutes);
        return minutes * 60_000;
    }

    /// <summary>
    /// Running build id from assembly/file version 1.0.&lt;buildId&gt;.
    /// Local unversioned 0.0.0 / 0.0.0.0 is not a comparable build.
    /// </summary>
    public static bool TryParseRunningBuildId(string? assemblyOrFileVersion, out int buildId)
    {
        buildId = 0;
        if (string.IsNullOrWhiteSpace(assemblyOrFileVersion)) return false;

        var raw = assemblyOrFileVersion.Trim();
        var plus = raw.IndexOf('+');
        if (plus >= 0) raw = raw[..plus];
        var space = raw.IndexOf(' ');
        if (space >= 0) raw = raw[..space];

        var parts = raw.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 3) return false;
        if (!int.TryParse(parts[0], out var major)) return false;
        if (!int.TryParse(parts[1], out var minor)) return false;
        if (!int.TryParse(parts[2], out var build)) return false;

        if (major == 0 && minor == 0 && build == 0) return false;
        if (major != 1 || minor != 0 || build <= 0) return false;

        buildId = build;
        return true;
    }

    public static bool IsUnversioned(string? assemblyOrFileVersion)
        => !TryParseRunningBuildId(assemblyOrFileVersion, out _);

    public static bool TryReadRelease(JsonElement? body, out DesktopReleaseInfo release)
    {
        release = default;
        if (body is not { } root || !JsonUtil.IsObject(root)) return false;

        var version = JsonUtil.TryString(root, "version");
        if (string.IsNullOrWhiteSpace(version)) return false;
        if (!JsonUtil.TryInt(root, "versionCode", out var versionCode) || versionCode <= 0)
            return false;

        var downloadUrl = JsonUtil.TryString(root, "downloadUrl");
        var fileName = JsonUtil.TryString(root, "fileName");
        release = new DesktopReleaseInfo(version.Trim(), versionCode, downloadUrl, fileName);
        return true;
    }

    /// <summary>
    /// A published release is newer only when the running build is versioned
    /// and versionCode is strictly greater. Unversioned 0.0.0 never updates.
    /// </summary>
    public static bool IsNewerThanRunning(string? runningVersion, int availableVersionCode)
    {
        if (availableVersionCode <= 0) return false;
        if (!TryParseRunningBuildId(runningVersion, out var runningBuildId)) return false;
        return availableVersionCode > runningBuildId;
    }

    public static bool ShouldReplaceRunningInstall => ReplaceWhileRunning;

    public static bool ShouldApplyNow(bool processAlreadyRunningWithUi)
        => ApplyOnlyAtNextStart && !processAlreadyRunningWithUi && !ReplaceWhileRunning;

    /// <summary>
    /// Resolve downloadUrl against the API base. Absolute http(s) stays as-is.
    /// Root-relative /api/... uses the API origin. Missing URL falls back to
    /// GET /api/desktop/release/download.
    /// </summary>
    public static string? ResolveDownloadUrl(string? apiBaseUrl, string? downloadUrl)
    {
        var baseUrl = (apiBaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl)) return null;

        var raw = string.IsNullOrWhiteSpace(downloadUrl) ? null : downloadUrl.Trim();
        if (raw == null)
            return Combine(baseUrl, DefaultDownloadPath);

        if (Uri.TryCreate(raw, UriKind.Absolute, out var abs)
            && (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps))
            return abs.ToString();

        if (raw.StartsWith('/') && Uri.TryCreate(baseUrl, UriKind.Absolute, out var apiUri))
            return apiUri.GetLeftPart(UriPartial.Authority) + raw;

        return Combine(baseUrl, raw.TrimStart('/'));
    }

    public static bool HasZipHeader(ReadOnlySpan<byte> header)
        => header.Length >= 2 && header[0] == 0x50 && header[1] == 0x4B;

    public static bool IsSafeZipEntryName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var normalized = name.Replace('\\', '/');
        if (normalized.StartsWith('/') || normalized.Contains("://", StringComparison.Ordinal))
            return false;
        if (normalized.Contains("..", StringComparison.Ordinal)) return false;
        if (Path.IsPathRooted(name)) return false;
        return true;
    }

    public static bool IsAllowedZipFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return false;
        foreach (var allowed in AllowedZipFileNames)
        {
            if (string.Equals(fileName, allowed, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Verify a downloaded zip before it is staged.</summary>
    public static bool TryVerifyZipFile(string? path, out string error)
    {
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                error = "missing zip";
                return false;
            }

            var info = new FileInfo(path);
            if (info.Length <= 0 || info.Length > MaxZipBytes)
            {
                error = "zip size";
                return false;
            }

            using (var fs = File.OpenRead(path))
            {
                Span<byte> header = stackalloc byte[2];
                if (fs.Read(header) < 2 || !HasZipHeader(header))
                {
                    error = "not a zip";
                    return false;
                }
            }

            using var zip = ZipFile.OpenRead(path);
            var sawExe = false;
            long uncompressed = 0;
            foreach (var entry in zip.Entries)
            {
                if (!IsSafeZipEntryName(entry.FullName))
                {
                    error = "unsafe zip entry";
                    return false;
                }

                uncompressed += entry.Length;
                if (uncompressed > MaxZipBytes)
                {
                    error = "zip too large";
                    return false;
                }

                var fileName = Path.GetFileName(entry.FullName.Replace('\\', '/'));
                if (string.Equals(fileName, ExeFileName, StringComparison.OrdinalIgnoreCase)
                    && entry.Length > 0)
                    sawExe = true;
            }

            if (!sawExe)
            {
                error = "zip missing Anchor.Desktop.exe";
                return false;
            }

            return true;
        }
        catch (Exception)
        {
            error = "zip unreadable";
            return false;
        }
    }

    /// <summary>
    /// Extract allowlisted files into a LocalAppData extract folder.
    /// Never writes LocalAppData config.json. Strips secrets from appsettings.
    /// </summary>
    public static bool TryExtractAllowlisted(string zipPath, string extractDir, out string error)
    {
        error = "";
        try
        {
            if (!TryVerifyZipFile(zipPath, out error)) return false;
            Directory.CreateDirectory(extractDir);
            foreach (var leftover in Directory.GetFiles(extractDir))
                File.Delete(leftover);

            using var zip = ZipFile.OpenRead(zipPath);
            foreach (var entry in zip.Entries)
            {
                var fileName = Path.GetFileName(entry.FullName.Replace('\\', '/'));
                if (!IsAllowedZipFileName(fileName) || entry.Length <= 0) continue;
                var dest = Path.Combine(extractDir, fileName);
                entry.ExtractToFile(dest, overwrite: true);
            }

            var exe = Path.Combine(extractDir, ExeFileName);
            if (!File.Exists(exe))
            {
                error = "extract missing exe";
                return false;
            }

            StripExtractedAppSettings(extractDir);
            var leakedConfig = Path.Combine(extractDir, ConfigFileName);
            if (File.Exists(leakedConfig))
                File.Delete(leakedConfig);
            return true;
        }
        catch (Exception)
        {
            error = "extract failed";
            return false;
        }
    }

    /// <summary>
    /// Copy extracted allowlisted files into the install folder.
    /// Never writes config.json or secrets into the install folder.
    /// Never touches LocalAppData config.json.
    /// </summary>
    public static bool TryCopyExtractToInstall(
        string extractDir,
        string installDir,
        string localAppDataConfigPath,
        out string error)
    {
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(extractDir) || !Directory.Exists(extractDir))
            {
                error = "missing extract";
                return false;
            }

            if (string.IsNullOrWhiteSpace(installDir))
            {
                error = "missing install";
                return false;
            }

            Directory.CreateDirectory(installDir);
            var configBefore = ReadIfExists(localAppDataConfigPath);

            foreach (var name in AllowedZipFileNames)
            {
                var src = Path.Combine(extractDir, name);
                if (!File.Exists(src)) continue;
                if (string.Equals(name, ConfigFileName, StringComparison.OrdinalIgnoreCase))
                    continue;

                var dest = Path.Combine(installDir, name);
                if (string.Equals(name, AppSettingsFileName, StringComparison.OrdinalIgnoreCase))
                {
                    var json = File.ReadAllText(src);
                    File.WriteAllText(dest, ShippedAppSettingsSecrets.StripSecrets(json));
                }
                else
                {
                    File.Copy(src, dest, overwrite: true);
                }
            }

            var installConfig = Path.Combine(installDir, ConfigFileName);
            if (File.Exists(installConfig))
                File.Delete(installConfig);

            var settingsPath = Path.Combine(installDir, AppSettingsFileName);
            if (File.Exists(settingsPath))
            {
                var json = File.ReadAllText(settingsPath);
                if (ShippedAppSettingsSecrets.HasShippedSecrets(json))
                    File.WriteAllText(settingsPath, ShippedAppSettingsSecrets.StripSecrets(json));
            }

            var configAfter = ReadIfExists(localAppDataConfigPath);
            if (!string.Equals(configBefore, configAfter, StringComparison.Ordinal))
            {
                error = "config.json changed";
                return false;
            }

            if (!File.Exists(Path.Combine(installDir, ExeFileName)))
            {
                error = "install missing exe";
                return false;
            }

            return true;
        }
        catch (IOException)
        {
            error = "install locked";
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            error = "install not writable";
            return false;
        }
        catch (Exception)
        {
            error = "copy failed";
            return false;
        }
    }

    public static string DataDir(string localAppData)
        => Path.Combine(localAppData, DataDirName);

    public static string UpdatesDir(string localAppData)
        => Path.Combine(DataDir(localAppData), UpdatesDirName);

    public static string StagedZipPath(string localAppData)
        => Path.Combine(UpdatesDir(localAppData), StagedZipFileName);

    public static string StagedMetaPath(string localAppData)
        => Path.Combine(UpdatesDir(localAppData), StagedMetaFileName);

    public static string ExtractDir(string localAppData)
        => Path.Combine(UpdatesDir(localAppData), ExtractDirName);

    public static string LocalConfigPath(string localAppData)
        => Path.Combine(DataDir(localAppData), ConfigFileName);

    public static bool TryReadStagedMeta(string? json, out int versionCode, out string version)
    {
        versionCode = 0;
        version = "";
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!TryReadRelease(doc.RootElement, out var release) && !TryReadMeta(doc.RootElement, out release))
                return false;
            versionCode = release.VersionCode;
            version = release.Version;
            return versionCode > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static string WriteStagedMeta(DesktopReleaseInfo release)
        => JsonSerializer.Serialize(new
        {
            version = release.Version,
            versionCode = release.VersionCode,
            downloadUrl = release.DownloadUrl,
            fileName = release.FileName
        });

    public static bool ShouldKeepStaged(int stagedVersionCode, string? runningVersion)
        => IsNewerThanRunning(runningVersion, stagedVersionCode);

    /// <summary>
    /// Copy only after this start PID has exited and no other Anchor Desktop
    /// session is running. Never replace a mid-session install.
    /// </summary>
    public static bool ShouldCopyAfterHelperWait(bool anchorDesktopStillRunning)
        => !ReplaceWhileRunning && !anchorDesktopStillRunning;

    /// <summary>cmd.exe arguments that actually run the helper .cmd.</summary>
    public static string HelperLaunchArguments(string scriptPath)
        => "/d /c call " + QuoteCmd(scriptPath);

    public static string QuoteCmd(string value)
        => "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";

    /// <summary>
    /// Wait for this start PID, skip copy if any Anchor Desktop process is
    /// still running, copy allowlisted files, keep staging on copy failure,
    /// never taskkill, never touch LocalAppData config.json.
    /// </summary>
    public static string BuildHelperScript(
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

        var zipPath = StagedZipPath(localAppData);
        var metaPath = StagedMetaPath(localAppData);
        var extractExe = Path.Combine(extractDir, ExeFileName);
        var installExe = Path.Combine(installDir, ExeFileName);
        var extractSettings = Path.Combine(extractDir, AppSettingsFileName);
        var installSettings = Path.Combine(installDir, AppSettingsFileName);
        var extractInstallTxt = Path.Combine(extractDir, InstallTxtFileName);
        var installInstallTxt = Path.Combine(installDir, InstallTxtFileName);
        var installConfig = Path.Combine(installDir, ConfigFileName);

        // Wait for this Anchor Desktop PID only. Never taskkill other processes.
        // If another Anchor Desktop session started, leave the install alone.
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
            tasklist /FI "IMAGENAME eq {RunningImageName}" /NH | find /I "{RunningImageName}" >nul
            if not errorlevel 1 goto done
            if not exist {QuoteCmd(extractExe)} goto start
            copy /Y {QuoteCmd(extractExe)} {QuoteCmd(installExe)} >nul
            if errorlevel 1 goto start
            if exist {QuoteCmd(extractSettings)} copy /Y {QuoteCmd(extractSettings)} {QuoteCmd(installSettings)} >nul
            if exist {QuoteCmd(extractInstallTxt)} copy /Y {QuoteCmd(extractInstallTxt)} {QuoteCmd(installInstallTxt)} >nul
            if exist {QuoteCmd(installConfig)} del /F /Q {QuoteCmd(installConfig)} >nul
            if exist {QuoteCmd(zipPath)} del /F /Q {QuoteCmd(zipPath)} >nul
            if exist {QuoteCmd(metaPath)} del /F /Q {QuoteCmd(metaPath)} >nul
            :start
            if exist {QuoteCmd(exePath)} start "" {QuoteCmd(exePath)}{argTail}
            :done
            del /F /Q "%~f0" >nul
            """;
    }

    private static bool TryReadMeta(JsonElement root, out DesktopReleaseInfo release)
        => TryReadRelease(root, out release);

    private static void StripExtractedAppSettings(string extractDir)
    {
        var path = Path.Combine(extractDir, AppSettingsFileName);
        if (!File.Exists(path)) return;
        var json = File.ReadAllText(path);
        File.WriteAllText(path, ShippedAppSettingsSecrets.StripSecrets(json));
    }

    private static string? ReadIfExists(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        return File.ReadAllText(path);
    }

    private static string Combine(string baseUrl, string relative)
        => $"{baseUrl.TrimEnd('/')}/{relative.TrimStart('/')}";
}

internal readonly record struct DesktopReleaseInfo(
    string Version,
    int VersionCode,
    string? DownloadUrl,
    string? FileName);

using System.IO.Compression;
using System.Text.Json;
using Anchor.Desktop;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class StagedUpdatePolicyTests
{
    [Fact]
    public void Reads_updateCheckMin_from_shell_config_and_does_not_hardcode_sixty()
    {
        using var config = JsonDocument.Parse("""{ "updateCheckMin": 15, "homeLayer": { "enabled": true } }""");

        Assert.True(StagedUpdatePolicy.TryReadUpdateCheckMin(config.RootElement, configOk: true, out var minutes));
        Assert.Equal(15, minutes);
        Assert.True(StagedUpdatePolicy.ShouldCheckOrPoll(
            safeCli: false, shiftHeldAtStart: false, configOk: true, updateCheckMin: minutes));
        Assert.Equal(15 * 60_000, StagedUpdatePolicy.PollIntervalMs(minutes));
        Assert.NotEqual(StagedUpdatePolicy.PollIntervalMs(StagedUpdatePolicy.ApiDefaultUpdateCheckMin),
            StagedUpdatePolicy.PollIntervalMs(minutes));
    }

    [Fact]
    public void Does_not_invent_an_interval_when_config_is_unreachable_missing_or_not_positive()
    {
        Assert.False(StagedUpdatePolicy.TryReadUpdateCheckMin(config: null, configOk: false, out var minutes));
        Assert.Equal(0, minutes);
        Assert.False(StagedUpdatePolicy.ShouldCheckOrPoll(
            safeCli: false, shiftHeldAtStart: false, configOk: false, updateCheckMin: 60));

        using var missing = JsonDocument.Parse("""{ "homeLayer": { "enabled": true } }""");
        Assert.False(StagedUpdatePolicy.TryReadUpdateCheckMin(missing.RootElement, configOk: true, out minutes));
        Assert.False(StagedUpdatePolicy.ShouldCheckOrPoll(
            safeCli: false, shiftHeldAtStart: false, configOk: true, updateCheckMin: null));

        using var zero = JsonDocument.Parse("""{ "updateCheckMin": 0 }""");
        Assert.False(StagedUpdatePolicy.TryReadUpdateCheckMin(zero.RootElement, configOk: true, out minutes));

        using var negative = JsonDocument.Parse("""{ "updateCheckMin": -5 }""");
        Assert.False(StagedUpdatePolicy.TryReadUpdateCheckMin(negative.RootElement, configOk: true, out minutes));
        Assert.Equal(0, StagedUpdatePolicy.PollIntervalMs(0));
    }

    [Fact]
    public void Parses_running_build_id_from_assembly_or_file_version()
    {
        Assert.True(StagedUpdatePolicy.TryParseRunningBuildId("1.0.1517", out var build));
        Assert.Equal(1517, build);
        Assert.True(StagedUpdatePolicy.TryParseRunningBuildId("1.0.1517.0", out build));
        Assert.Equal(1517, build);
        Assert.True(StagedUpdatePolicy.TryParseRunningBuildId("1.0.104+local", out build));
        Assert.Equal(104, build);
    }

    [Fact]
    public void Unversioned_local_zero_never_treats_a_release_as_newer()
    {
        Assert.False(StagedUpdatePolicy.TryParseRunningBuildId("0.0.0", out _));
        Assert.False(StagedUpdatePolicy.TryParseRunningBuildId("0.0.0.0", out _));
        Assert.True(StagedUpdatePolicy.IsUnversioned("0.0.0"));
        Assert.False(StagedUpdatePolicy.IsNewerThanRunning("0.0.0", 2000));
        Assert.False(StagedUpdatePolicy.IsNewerThanRunning("0.0.0.0", 2000));
        Assert.False(StagedUpdatePolicy.ShouldKeepStaged(2000, "0.0.0"));
    }

    [Fact]
    public void Newer_versionCode_is_newer_equal_or_older_is_not()
    {
        Assert.True(StagedUpdatePolicy.IsNewerThanRunning("1.0.100.0", 101));
        Assert.False(StagedUpdatePolicy.IsNewerThanRunning("1.0.100.0", 100));
        Assert.False(StagedUpdatePolicy.IsNewerThanRunning("1.0.100.0", 99));
        Assert.False(StagedUpdatePolicy.IsNewerThanRunning("1.0.100.0", 0));
    }

    [Fact]
    public void Reads_release_json_and_resolves_downloadUrl_against_api_base()
    {
        using var body = JsonDocument.Parse("""
            {
              "version": "1.0.2000",
              "versionCode": 2000,
              "fileName": "Anchor.Desktop-1.0.2000.zip",
              "downloadUrl": "/api/desktop/release/download"
            }
            """);

        Assert.True(StagedUpdatePolicy.TryReadRelease(body.RootElement, out var release));
        Assert.Equal(2000, release.VersionCode);
        Assert.Equal("1.0.2000", release.Version);

        const string apiBase = "http://185.193.66.50:31247/api";
        Assert.Equal(
            "http://185.193.66.50:31247/api/desktop/release/download",
            StagedUpdatePolicy.ResolveDownloadUrl(apiBase, release.DownloadUrl));
        Assert.Equal(
            "http://185.193.66.50:31247/api/desktop/release/download",
            StagedUpdatePolicy.ResolveDownloadUrl(apiBase, downloadUrl: null));
        Assert.Equal(
            "https://cdn.example/desktop.zip",
            StagedUpdatePolicy.ResolveDownloadUrl(apiBase, "https://cdn.example/desktop.zip"));
        Assert.Equal(
            "http://185.193.66.50:31247/api/desktop/release/download",
            StagedUpdatePolicy.ResolveDownloadUrl(apiBase, "desktop/release/download"));
    }

    [Fact]
    public void Zip_verify_accepts_a_real_package_and_rejects_non_zip_or_traversal()
    {
        var root = NewTempDir();
        try
        {
            var good = WriteZip(root, "good.zip",
                ("Anchor.Desktop.exe", "exe-bytes"),
                ("appsettings.json", """{ "apiBaseUrl": "http://example/api", "deviceKey": "", "anchorApiKey": "" }"""),
                ("INSTALL.txt", "install"));
            Assert.True(StagedUpdatePolicy.TryVerifyZipFile(good, out var error), error);

            var notZip = Path.Combine(root, "not.zip");
            File.WriteAllText(notZip, "hello");
            Assert.False(StagedUpdatePolicy.TryVerifyZipFile(notZip, out error));

            var traversal = WriteZip(root, "bad.zip", ("../Anchor.Desktop.exe", "exe-bytes"));
            Assert.False(StagedUpdatePolicy.TryVerifyZipFile(traversal, out error));
            Assert.False(StagedUpdatePolicy.IsSafeZipEntryName("../Anchor.Desktop.exe"));
            Assert.True(StagedUpdatePolicy.IsSafeZipEntryName("Anchor.Desktop.exe"));
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public void Safe_mode_skips_check_download_and_apply()
    {
        Assert.False(StagedUpdatePolicy.MayCheckDownloadOrApply(safeCli: true, shiftHeldAtStart: false));
        Assert.False(StagedUpdatePolicy.MayCheckDownloadOrApply(safeCli: false, shiftHeldAtStart: true));
        Assert.True(StagedUpdatePolicy.MayCheckDownloadOrApply(safeCli: false, shiftHeldAtStart: false));
        Assert.False(StagedUpdatePolicy.ShouldCheckOrPoll(
            safeCli: true, shiftHeldAtStart: false, configOk: true, updateCheckMin: 60));
        Assert.True(StagedUpdatePolicy.MayCheckDownloadOrApply(safeCli: false, shiftHeldAtStart: false));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: true, safeCli: false, shiftHeld: false));
        Assert.True(StagedUpdatePolicy.MayCheckDownloadOrApply(safeCli: false, shiftHeldAtStart: false));
    }

    [Fact]
    public void Never_replaces_the_running_install_or_restarts_mid_session()
    {
        Assert.False(StagedUpdatePolicy.ReplaceWhileRunning);
        Assert.False(StagedUpdatePolicy.RestartMidSession);
        Assert.True(StagedUpdatePolicy.ApplyOnlyAtNextStart);
        Assert.False(StagedUpdatePolicy.KillOtherUserProcesses);
        Assert.False(StagedUpdatePolicy.ShouldReplaceRunningInstall);
        Assert.False(StagedUpdatePolicy.ShouldApplyNow(processAlreadyRunningWithUi: true));
        Assert.True(StagedUpdatePolicy.ShouldApplyNow(processAlreadyRunningWithUi: false));
        Assert.False(StagedUpdatePolicy.AllowModal);
        Assert.False(StagedUpdatePolicy.AllowTopmost);
        Assert.False(StagedUpdatePolicy.AllowFullscreen);
        Assert.False(StagedUpdatePolicy.AllowOverlay);
        Assert.False(StagedUpdatePolicy.AllowLock);
        Assert.Equal("Anchor Desktop update ready", StagedUpdatePolicy.BalloonText);
        Assert.Equal("desktop/shell-config", StagedUpdatePolicy.ShellConfigPath);
        Assert.Equal("desktop/release", StagedUpdatePolicy.ReleasePath);
        Assert.Equal("desktop/release/download", StagedUpdatePolicy.DefaultDownloadPath);
        Assert.False(StagedUpdatePolicy.ShouldCopyAfterHelperWait(anchorDesktopStillRunning: true));
        Assert.True(StagedUpdatePolicy.ShouldCopyAfterHelperWait(anchorDesktopStillRunning: false));
        Assert.Equal("cmd.exe", StagedUpdatePolicy.HelperCmdExeName);
        Assert.Equal("/d /c call \"C:\\updates\\apply-staged-update.cmd\"",
            StagedUpdatePolicy.HelperLaunchArguments(@"C:\updates\apply-staged-update.cmd"));
    }

    [Fact]
    public void Helper_script_waits_skips_running_session_and_keeps_local_config()
    {
        var script = StagedUpdatePolicy.BuildHelperScript(
            pid: 4242,
            installDir: @"C:\Anchor\app",
            extractDir: @"C:\Users\me\AppData\Local\AnchorDesktop\updates\extract",
            exePath: @"C:\Anchor\app\Anchor.Desktop.exe",
            localAppData: @"C:\Users\me\AppData\Local",
            args: ["--no-home"]);

        Assert.Contains("PID=4242", script);
        Assert.Contains("tasklist /FI \"PID eq %PID%\"", script);
        Assert.Contains("IMAGENAME eq Anchor.Desktop.exe", script);
        Assert.Contains("if not errorlevel 1 goto done", script);
        Assert.Contains("if errorlevel 1 goto start", script);
        Assert.DoesNotContain("taskkill", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(Path.Combine(@"C:\Anchor\app", StagedUpdatePolicy.ConfigFileName), script);
        Assert.DoesNotContain(
            StagedUpdatePolicy.LocalConfigPath(@"C:\Users\me\AppData\Local"),
            script,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains("--no-home", script);
        Assert.Contains("goto start", script);
        Assert.True(script.IndexOf("IMAGENAME eq Anchor.Desktop.exe", StringComparison.Ordinal)
            < script.IndexOf("copy /Y", StringComparison.Ordinal));
        Assert.True(script.IndexOf("if errorlevel 1 goto start", StringComparison.Ordinal)
            < script.IndexOf(StagedUpdatePolicy.StagedZipFileName, StringComparison.Ordinal));
        Assert.False(StagedUpdatePolicy.KillOtherUserProcesses);
        Assert.False(StagedUpdatePolicy.WriteSecretsToInstallFolder);
    }

    [Fact]
    public void Apply_copies_allowlisted_files_strips_secrets_and_preserves_local_config()
    {
        var root = NewTempDir();
        try
        {
            var zip = WriteZip(root, "pkg.zip",
                ("Anchor.Desktop.exe", "new-exe"),
                ("appsettings.json", """
                    {
                      "apiBaseUrl": "http://185.193.66.50:31247/api",
                      "deviceKey": "placeholder-device",
                      "anchorApiKey": "placeholder-anchor",
                      "autostart": true,
                      "desktopLockEnforcement": false
                    }
                    """),
                ("INSTALL.txt", "new-install"),
                ("config.json", """{ "deviceKey": "should-not-land-in-install" }"""));

            var extract = Path.Combine(root, "extract");
            Assert.True(StagedUpdatePolicy.TryExtractAllowlisted(zip, extract, out var extractError), extractError);
            Assert.False(File.Exists(Path.Combine(extract, "config.json")));
            Assert.False(ShippedAppSettingsSecrets.HasShippedSecrets(
                File.ReadAllText(Path.Combine(extract, StagedUpdatePolicy.AppSettingsFileName))));

            var install = Path.Combine(root, "install");
            Directory.CreateDirectory(install);
            File.WriteAllText(Path.Combine(install, StagedUpdatePolicy.ExeFileName), "old-exe");

            var localConfig = Path.Combine(root, "AnchorDesktop", "config.json");
            Directory.CreateDirectory(Path.GetDirectoryName(localConfig)!);
            const string saved = """{ "deviceKey": "saved-device", "anchorApiKey": "saved-anchor" }""";
            File.WriteAllText(localConfig, saved);

            Assert.True(StagedUpdatePolicy.TryCopyExtractToInstall(extract, install, localConfig, out var copyError), copyError);
            Assert.Equal("new-exe", File.ReadAllText(Path.Combine(install, StagedUpdatePolicy.ExeFileName)));
            Assert.Equal("new-install", File.ReadAllText(Path.Combine(install, StagedUpdatePolicy.InstallTxtFileName)));
            Assert.False(File.Exists(Path.Combine(install, "config.json")));
            Assert.Equal(saved, File.ReadAllText(localConfig));
            var shipped = File.ReadAllText(Path.Combine(install, StagedUpdatePolicy.AppSettingsFileName));
            Assert.False(ShippedAppSettingsSecrets.HasShippedSecrets(shipped));
            Assert.DoesNotContain("placeholder-device", shipped);
            Assert.Contains("desktopLockEnforcement", shipped);
            Assert.False(StagedUpdatePolicy.WriteSecretsToInstallFolder);
        }
        finally
        {
            TryDeleteDir(root);
        }
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_staged_update_is_added()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
        Assert.True(PcSafety.IsEmergencyExitHotkey(PcSafety.EmergencyExitModifiers, PcSafety.VkQ));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: true, shiftHeld: false));
        Assert.False(LauncherHotkeyPolicy.AllowAutoUpdate);
    }

    private static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "anchor-staged-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string WriteZip(string dir, string zipName, params (string Name, string Content)[] files)
    {
        var zipPath = Path.Combine(dir, zipName);
        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var (name, content) in files)
        {
            var entry = zip.CreateEntry(name);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(content);
        }

        return zipPath;
    }

    private static void TryDeleteDir(string dir)
    {
        try { Directory.Delete(dir, recursive: true); }
        catch { /* temp cleanup is best-effort */ }
    }
}

using System.Diagnostics;
using System.Net.Http.Headers;

namespace Anchor.Desktop;

/// <summary>
/// Checks GET /api/desktop/release on normal start, then every shell-config
/// updateCheckMin minutes. Stages a verified newer zip under LocalAppData.
/// Never replaces the running install, never restarts mid-session, never
/// shows a modal. Safe mode never constructs this service.
/// </summary>
internal sealed class StagedUpdateService : IDisposable
{
    private readonly ApiClient _api;
    private readonly AppConfig _config;
    private readonly NotifyIcon _tray;
    private readonly bool _enabled;
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly HttpClient _downloadHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(StagedUpdatePolicy.DownloadTimeoutSeconds)
    };

    private bool _checkInFlight;
    private bool _disposed;

    public StagedUpdateService(ApiClient api, AppConfig config, NotifyIcon tray, bool safeCli, bool shiftHeldAtStart)
    {
        _api = api;
        _config = config;
        _tray = tray;
        _enabled = StagedUpdatePolicy.MayCheckDownloadOrApply(safeCli, shiftHeldAtStart);
        if (!_enabled) return;

        _timer.Tick += (_, _) => _ = CheckAsync("timer");
        _ = CheckAsync("start");
    }

    public bool Enabled => _enabled;

    private async Task CheckAsync(string reason)
    {
        if (!_enabled || _disposed || _checkInFlight) return;
        _checkInFlight = true;
        try
        {
            var cfg = await _api.GetAsync(StagedUpdatePolicy.ShellConfigPath).ConfigureAwait(true);
            var configOk = cfg is { } c && JsonUtil.IsObject(c);
            if (!StagedUpdatePolicy.TryReadUpdateCheckMin(cfg, configOk, out var minutes)
                || !StagedUpdatePolicy.ShouldCheckOrPoll(
                    safeCli: false,
                    shiftHeldAtStart: false,
                    configOk,
                    minutes))
            {
                // Unreachable or missing/not positive: skip this check. Do not invent 60.
                AppLog.Info($"Staged update skip ({reason}): shell-config updateCheckMin unavailable");
                StopTimer();
                return;
            }

            Schedule(minutes);
            await CheckReleaseAndStageAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Error($"StagedUpdate CheckAsync ({reason})", ex);
        }
        finally
        {
            _checkInFlight = false;
        }
    }

    private async Task CheckReleaseAndStageAsync()
    {
        try
        {
            if (!TryReadRunningVersion(out var runningVersion))
            {
                AppLog.Info("Staged update skip: running build is unversioned");
                return;
            }

            var body = await _api.GetAsync(StagedUpdatePolicy.ReleasePath).ConfigureAwait(true);
            if (!StagedUpdatePolicy.TryReadRelease(body, out var release))
                return;

            if (!StagedUpdatePolicy.IsNewerThanRunning(runningVersion, release.VersionCode))
                return;

            if (AlreadyStaged(release.VersionCode))
                return;

            if (await TryDownloadAndStageAsync(release).ConfigureAwait(true))
                ShowReadyBalloon();
        }
        catch (Exception ex)
        {
            AppLog.Error("StagedUpdate CheckReleaseAndStageAsync", ex);
        }
    }

    private async Task<bool> TryDownloadAndStageAsync(DesktopReleaseInfo release)
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var updatesDir = StagedUpdatePolicy.UpdatesDir(localAppData);
        var tmpPath = Path.Combine(updatesDir, "download.tmp");
        var stagedZip = StagedUpdatePolicy.StagedZipPath(localAppData);
        var stagedMeta = StagedUpdatePolicy.StagedMetaPath(localAppData);

        try
        {
            Directory.CreateDirectory(updatesDir);
            var url = StagedUpdatePolicy.ResolveDownloadUrl(_config.ApiBaseUrl, release.DownloadUrl);
            if (string.IsNullOrWhiteSpace(url))
                return false;

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/zip"));
            req.Headers.TryAddWithoutValidation("X-Platform", "windows");
            if (!string.IsNullOrWhiteSpace(_config.DeviceKey))
                req.Headers.TryAddWithoutValidation("X-Device-Key", _config.DeviceKey);
            if (!string.IsNullOrWhiteSpace(_config.AnchorApiKey))
                req.Headers.TryAddWithoutValidation("X-Anchor-Key", _config.AnchorApiKey);

            using var res = await _downloadHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead)
                .ConfigureAwait(false);
            if (!res.IsSuccessStatusCode)
            {
                AppLog.Info($"Staged update download HTTP {(int)res.StatusCode}");
                return false;
            }

            if (res.Content.Headers.ContentLength is > StagedUpdatePolicy.MaxZipBytes)
            {
                AppLog.Info("Staged update download exceeds size cap");
                return false;
            }

            await using (var input = await res.Content.ReadAsStreamAsync().ConfigureAwait(false))
            await using (var output = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81_920];
                long total = 0;
                int read;
                while ((read = await input.ReadAsync(buffer).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > StagedUpdatePolicy.MaxZipBytes)
                    {
                        AppLog.Info("Staged update download exceeded size cap while reading");
                        return false;
                    }

                    await output.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
                }
            }

            if (!StagedUpdatePolicy.TryVerifyZipFile(tmpPath, out var verifyError))
            {
                AppLog.Info($"Staged update zip rejected: {verifyError}");
                return false;
            }

            File.Copy(tmpPath, stagedZip, overwrite: true);
            File.WriteAllText(stagedMeta, StagedUpdatePolicy.WriteStagedMeta(release));
            AppLog.Info($"Staged desktop update {release.Version} ({release.VersionCode})");
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("StagedUpdate download/stage failed", ex);
            return false;
        }
        finally
        {
            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); }
            catch { /* ignore */ }
        }
    }

    private bool AlreadyStaged(int versionCode)
    {
        try
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var zip = StagedUpdatePolicy.StagedZipPath(localAppData);
            var meta = StagedUpdatePolicy.StagedMetaPath(localAppData);
            if (!File.Exists(zip) || !File.Exists(meta)) return false;
            if (!StagedUpdatePolicy.TryVerifyZipFile(zip, out _)) return false;
            if (!StagedUpdatePolicy.TryReadStagedMeta(File.ReadAllText(meta), out var stagedCode, out _))
                return false;
            return stagedCode == versionCode;
        }
        catch (Exception ex)
        {
            AppLog.Error("StagedUpdate AlreadyStaged", ex);
            return false;
        }
    }

    private void ShowReadyBalloon()
    {
        try
        {
            _tray.ShowBalloonTip(
                StagedUpdatePolicy.BalloonTimeoutMs,
                StagedUpdatePolicy.BalloonTitle,
                StagedUpdatePolicy.BalloonText,
                ToolTipIcon.Info);
            AppLog.Info("Staged update balloon: update ready");
        }
        catch (Exception ex)
        {
            AppLog.Error("StagedUpdate ShowBalloonTip", ex);
        }
    }

    private void Schedule(int minutes)
    {
        var interval = StagedUpdatePolicy.PollIntervalMs(minutes);
        if (interval <= 0)
        {
            StopTimer();
            return;
        }

        _timer.Stop();
        _timer.Interval = interval;
        _timer.Start();
    }

    private void StopTimer()
    {
        try { _timer.Stop(); }
        catch { /* ignore */ }
    }

    internal static bool TryReadRunningVersion(out string version)
    {
        version = "";
        try
        {
            var path = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                var info = FileVersionInfo.GetVersionInfo(path);
                if (StagedUpdatePolicy.TryParseRunningBuildId(info.FileVersion, out _))
                {
                    version = info.FileVersion ?? "";
                    return true;
                }

                if (StagedUpdatePolicy.TryParseRunningBuildId(info.ProductVersion, out _))
                {
                    version = info.ProductVersion ?? "";
                    return true;
                }
            }

            var asm = typeof(StagedUpdateService).Assembly.GetName().Version?.ToString();
            if (StagedUpdatePolicy.TryParseRunningBuildId(asm, out _))
            {
                version = asm ?? "";
                return true;
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("StagedUpdate TryReadRunningVersion", ex);
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopTimer();
        try { _timer.Dispose(); }
        catch (Exception ex) { AppLog.Error("staged update timer dispose", ex); }
        try { _downloadHttp.Dispose(); }
        catch (Exception ex) { AppLog.Error("staged update http dispose", ex); }
    }
}

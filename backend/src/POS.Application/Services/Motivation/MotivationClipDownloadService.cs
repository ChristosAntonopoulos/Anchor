using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace POS.Application.Services.Motivation;

public sealed class MotivationClipDownloadResult
{
    public required string FilePath { get; init; }
    public required string Title { get; init; }
    public required int DurationSec { get; init; }
    public required string FileName { get; init; }
}

public sealed class MotivationClipDownloadException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }

    public MotivationClipDownloadException(int statusCode, string code, string message)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }
}

/// <summary>
/// Downloads a public media URL via yt-dlp (size/time capped) and remuxes to h264/aac mp4 with ffmpeg.
/// </summary>
public class MotivationClipDownloadService
{
    public const long MaxBytes = 80_000_000;
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(3);

    private readonly ILogger<MotivationClipDownloadService> _logger;

    public MotivationClipDownloadService(ILogger<MotivationClipDownloadService> logger)
    {
        _logger = logger;
    }

    public async Task<MotivationClipDownloadResult> DownloadAsync(
        Uri url,
        string? preferredTitle,
        CancellationToken ct)
    {
        var workDir = Path.Combine(Path.GetTempPath(), "motivation-dl", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDir);
        var rawPattern = Path.Combine(workDir, "raw.%(ext)s");
        var mp4Path = Path.Combine(workDir, "clip.mp4");

        try
        {
            var metaJson = await RunYtDlpJsonAsync(url.AbsoluteUri, ct);
            var (title, durationSec) = ParseMeta(metaJson, preferredTitle);
            ClassifyYtDlpErrors(metaJson);

            var (dlCode, dlOut, dlErr) = await RunProcessCaptureAsync(
                "yt-dlp",
                new[]
                {
                    "--no-playlist",
                    "--no-warnings",
                    "--newline",
                    "--max-filesize", $"{MaxBytes}",
                    "--socket-timeout", "30",
                    "-f", "bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/bv*+ba/b",
                    "--merge-output-format", "mp4",
                    "-o", rawPattern,
                    "--print", "after_move:filepath",
                    url.AbsoluteUri,
                },
                workDir,
                DownloadTimeout,
                ct);

            // yt-dlp may fail after partial download; classify stderr.
            // Exit code checked via exception path below if we throw — capture path from stdout lines.
            string? downloaded = null;
            foreach (var line in (dlOut ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Reverse())
            {
                if (File.Exists(line)) { downloaded = line; break; }
            }
            if (downloaded == null)
            {
                downloaded = Directory.GetFiles(workDir)
                    .Where(f => Path.GetFileName(f) != "clip.mp4")
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault(f =>
                    {
                        var name = Path.GetFileName(f);
                        return name.StartsWith("raw.", StringComparison.OrdinalIgnoreCase) ||
                               name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                               name.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase) ||
                               name.EndsWith(".webm", StringComparison.OrdinalIgnoreCase) ||
                               name.EndsWith(".m4a", StringComparison.OrdinalIgnoreCase);
                    });
            }

            if (dlCode != 0 && (downloaded == null || !File.Exists(downloaded)))
                throw ClassifyYtDlpExit(dlErr + "\n" + dlOut);

            if (downloaded == null || !File.Exists(downloaded))
                throw new MotivationClipDownloadException(422, "unsupported", "Download produced no media file.");

            var len = new FileInfo(downloaded).Length;
            if (len <= 0 || len > MaxBytes)
                throw new MotivationClipDownloadException(422, "too_large", "Clip exceeds the 80MB limit.");

            await RunProcessAsync(
                "ffmpeg",
                new[]
                {
                    "-y",
                    "-i", downloaded,
                    "-c:v", "libx264",
                    "-preset", "veryfast",
                    "-crf", "23",
                    "-c:a", "aac",
                    "-b:a", "128k",
                    "-movflags", "+faststart",
                    "-pix_fmt", "yuv420p",
                    mp4Path,
                },
                workDir,
                DownloadTimeout,
                ct);

            if (!File.Exists(mp4Path))
                throw new MotivationClipDownloadException(422, "transcode", "Could not remux clip to mp4.");

            var outLen = new FileInfo(mp4Path).Length;
            if (outLen <= 0 || outLen > MaxBytes)
                throw new MotivationClipDownloadException(422, "too_large", "Clip exceeds the 80MB limit.");

            if (durationSec <= 0)
                durationSec = await ProbeDurationAsync(mp4Path, ct);

            var safeTitle = string.IsNullOrWhiteSpace(title) ? "Motivation clip" : title.Trim();
            if (safeTitle.Length > 200) safeTitle = safeTitle[..200];

            return new MotivationClipDownloadResult
            {
                FilePath = mp4Path,
                Title = safeTitle,
                DurationSec = Math.Max(1, durationSec),
                FileName = "clip.mp4",
            };
        }
        catch (MotivationClipDownloadException)
        {
            TryDeleteDir(workDir);
            throw;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            TryDeleteDir(workDir);
            throw new MotivationClipDownloadException(422, "timeout", "Download timed out.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Motivation from-url failed for {Url}", url);
            TryDeleteDir(workDir);
            throw ClassifyProcessFailure(ex);
        }
    }

    public void Cleanup(MotivationClipDownloadResult result)
    {
        try
        {
            var dir = Path.GetDirectoryName(result.FilePath);
            if (!string.IsNullOrEmpty(dir)) TryDeleteDir(dir);
        }
        catch
        {
            // best-effort
        }
    }

    private async Task<string> RunYtDlpJsonAsync(string url, CancellationToken ct)
    {
        var (code, stdout, stderr) = await RunProcessCaptureAsync(
            "yt-dlp",
            new[]
            {
                "--no-playlist",
                "--no-warnings",
                "--skip-download",
                "-J",
                url,
            },
            Path.GetTempPath(),
            TimeSpan.FromSeconds(90),
            ct);

        if (code != 0)
            throw ClassifyYtDlpExit(stderr + "\n" + stdout);

        return stdout;
    }

    private static (string Title, int DurationSec) ParseMeta(string json, string? preferredTitle)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var title = preferredTitle;
            if (string.IsNullOrWhiteSpace(title) && root.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String)
                title = t.GetString();
            var durationSec = 0;
            if (root.TryGetProperty("duration", out var d))
            {
                if (d.ValueKind == JsonValueKind.Number && d.TryGetDouble(out var secs))
                    durationSec = (int)Math.Round(secs);
            }
            return (title ?? string.Empty, durationSec);
        }
        catch
        {
            return (preferredTitle ?? string.Empty, 0);
        }
    }

    private static void ClassifyYtDlpErrors(string json)
    {
        // Some extractors still return JSON with availability flags.
        if (json.Contains("\"age_limit\":", StringComparison.Ordinal) &&
            json.Contains("\"age_limit\": 18", StringComparison.Ordinal))
        {
            // Not always blocked; leave to download. Age-restricted without cookies fails at download.
        }
    }

    private static MotivationClipDownloadException ClassifyYtDlpExit(string output)
    {
        var text = output ?? string.Empty;
        var lower = text.ToLowerInvariant();
        if (lower.Contains("age-restricted") || lower.Contains("sign in to confirm your age") || lower.Contains("age restricted"))
            return new MotivationClipDownloadException(422, "age_restricted", "This video is age-restricted and cannot be imported.");
        if (lower.Contains("drm") || lower.Contains("only images are available") || lower.Contains("digital rights"))
            return new MotivationClipDownloadException(422, "drm", "DRM-protected media cannot be imported.");
        if (lower.Contains("private video") || lower.Contains("login required") || lower.Contains("confirm you’re not a bot") || lower.Contains("confirm you're not a bot"))
            return new MotivationClipDownloadException(422, "blocked", "This video is private or blocked.");
        if (lower.Contains("unsupported url") || lower.Contains("no video formats") || lower.Contains("requested format is not available"))
            return new MotivationClipDownloadException(422, "unsupported", "This URL is not a supported media source.");
        if (lower.Contains("http error 403") || lower.Contains("http error 401"))
            return new MotivationClipDownloadException(422, "blocked", "Access to this media was blocked.");
        if (lower.Contains("timed out") || lower.Contains("timeout"))
            return new MotivationClipDownloadException(422, "timeout", "Download timed out.");
        return new MotivationClipDownloadException(422, "unsupported", "Could not import media from this URL.");
    }

    private static MotivationClipDownloadException ClassifyProcessFailure(Exception ex)
    {
        var text = ex.Message + "\n" + ex;
        return ClassifyYtDlpExit(text);
    }

    private async Task<int> ProbeDurationAsync(string path, CancellationToken ct)
    {
        try
        {
            var (_, stdout, _) = await RunProcessCaptureAsync(
                "ffprobe",
                new[]
                {
                    "-v", "error",
                    "-show_entries", "format=duration",
                    "-of", "default=noprint_wrappers=1:nokey=1",
                    path,
                },
                Path.GetTempPath(),
                TimeSpan.FromSeconds(30),
                ct);
            if (double.TryParse(stdout.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var secs))
                return (int)Math.Round(secs);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "ffprobe duration failed");
        }
        return 0;
    }

    private async Task RunProcessAsync(
        string fileName,
        IReadOnlyList<string> args,
        string workDir,
        TimeSpan timeout,
        CancellationToken ct)
    {
        var (code, stdout, stderr) = await RunProcessCaptureAsync(fileName, args, workDir, timeout, ct);
        if (code != 0)
        {
            _logger.LogWarning("{Tool} failed ({Code}): {Err}", fileName, code, Trim(stderr + stdout));
            if (fileName == "yt-dlp")
                throw ClassifyYtDlpExit(stderr + "\n" + stdout);
            throw new MotivationClipDownloadException(422, "transcode", "Could not process media.");
        }
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunProcessCaptureAsync(
        string fileName,
        IReadOnlyList<string> args,
        string workDir,
        TimeSpan timeout,
        CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(timeout);

        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        proc.OutputDataReceived += (_, e) => { if (e.Data != null) stdout.AppendLine(e.Data); };
        proc.ErrorDataReceived += (_, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };

        try
        {
            if (!proc.Start())
                throw new MotivationClipDownloadException(500, "tool", $"{fileName} failed to start.");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new MotivationClipDownloadException(500, "tool", $"{fileName} is not installed.");
        }

        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        try
        {
            await proc.WaitForExitAsync(linked.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            TryKill(proc);
            throw new MotivationClipDownloadException(422, "timeout", "Download timed out.");
        }

        return (proc.ExitCode, stdout.ToString(), stderr.ToString());
    }

    private static void TryKill(Process proc)
    {
        try
        {
            if (!proc.HasExited) proc.Kill(entireProcessTree: true);
        }
        catch
        {
            // ignore
        }
    }

    private static void TryDeleteDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // ignore
        }
    }

    private static string Trim(string s) =>
        s.Length <= 800 ? s : s[..800];
}

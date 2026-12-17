using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using POS.Application.DTOs.Motivation;
using POS.Application.Services.Motivation;
using POS.Shared.Results;

namespace POS.Api.Controllers;

[ApiController]
[Route("api/motivation")]
[Tags("Motivation")]
public class MotivationController : BaseController
{
    private const long MaxClipBytes = 80_000_000;

    private readonly MotivationClipService _clips;
    private readonly MotivationClipDownloadService _download;

    public MotivationController(MotivationClipService clips, MotivationClipDownloadService download)
    {
        _clips = clips;
        _download = download;
    }

    [HttpGet("clips")]
    [ProducesResponseType(typeof(ApiResponse<List<MotivationClipDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct)
        => Success(await _clips.ListAsync(ct));

    [HttpPost("clips")]
    [RequestSizeLimit(MaxClipBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxClipBytes)]
    [ProducesResponseType(typeof(ApiResponse<MotivationClipDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromForm] string? title,
        [FromForm] string? sourceUrl,
        [FromForm] int? durationSec,
        IFormFile? file,
        CancellationToken ct)
    {
        if (file == null || file.Length <= 0 || file.Length > MaxClipBytes)
            return BadRequest(new { message = "An mp4 file is required." });

        var name = file.FileName ?? "clip.mp4";
        if (!name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) &&
            file.ContentType is not ("video/mp4" or "application/octet-stream"))
        {
            return BadRequest(new { message = "Only mp4 clips are supported." });
        }

        await using var stream = file.OpenReadStream();
        var created = await _clips.CreateAsync(
            title ?? string.Empty,
            sourceUrl ?? string.Empty,
            name,
            durationSec ?? 0,
            stream,
            ct);
        return CreatedSuccess(created, "Clip created");
    }

    [HttpPost("clips/from-url")]
    [ProducesResponseType(typeof(ApiResponse<MotivationClipDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateFromUrl(
        [FromBody] FromUrlMotivationClipRequest request,
        CancellationToken ct)
    {
        if (!UrlSafety.TryValidatePublicHttpUrl(request.Url, out var uri, out var guardError))
            return BadRequest(new { message = guardError, code = "ssrf_blocked" });

        var existing = await _clips.FindBySourceUrlAsync(uri.AbsoluteUri, ct);
        if (existing != null)
            return Success(existing, "Clip already imported");

        MotivationClipDownloadResult? downloaded = null;
        try
        {
            downloaded = await _download.DownloadAsync(uri, request.Title, ct);
            await using var stream = System.IO.File.OpenRead(downloaded.FilePath);
            var created = await _clips.CreateAsync(
                downloaded.Title,
                uri.AbsoluteUri,
                downloaded.FileName,
                downloaded.DurationSec,
                stream,
                ct);
            return CreatedSuccess(created, "Clip imported");
        }
        catch (MotivationClipDownloadException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message, code = ex.Code });
        }
        finally
        {
            if (downloaded != null) _download.Cleanup(downloaded);
        }
    }

    [HttpPost("clips/reorder")]
    [ProducesResponseType(typeof(ApiResponse<List<MotivationClipDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reorder([FromBody] ReorderMotivationClipsRequest request, CancellationToken ct)
    {
        if (request.Ids == null || request.Ids.Count == 0)
            return BadRequest(new { message = "ids are required." });
        return Success(await _clips.ReorderAsync(request.Ids, ct));
    }

    [HttpPatch("clips/{id}")]
    [ProducesResponseType(typeof(ApiResponse<MotivationClipDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Patch(string id, [FromBody] PatchMotivationClipRequest request, CancellationToken ct)
    {
        var updated = await _clips.PatchAsync(id, request, ct);
        return updated == null ? NotFound(new { message = "Clip not found." }) : Success(updated);
    }

    [HttpDelete("clips/{id}")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var ok = await _clips.DeleteAsync(id, ct);
        return ok ? Success("Clip deleted") : NotFound(new { message = "Clip not found." });
    }

    [HttpGet("settings")]
    [ProducesResponseType(typeof(ApiResponse<MotivationSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
        => Success(await _clips.GetSettingsAsync(GetUserId(), ct));

    [HttpPut("settings")]
    [ProducesResponseType(typeof(ApiResponse<MotivationSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateMotivationSettingsRequest request,
        CancellationToken ct)
        => Success(await _clips.UpdateSettingsAsync(GetUserId(), request, ct), "Settings updated");

    /// <summary>
    /// Stream clip bytes with HTTP Range support (mp4 progressive playback).
    /// </summary>
    [HttpGet("clips/{id}/stream")]
    public async Task<IActionResult> Stream(string id, CancellationToken ct)
    {
        var opened = await _clips.OpenStreamAsync(id, ct);
        if (opened == null) return NotFound();

        var (stream, fileName, length) = opened.Value;
        HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        Response.Headers.AcceptRanges = "bytes";
        Response.ContentType = "video/mp4";

        var rangeHeader = Request.Headers.Range.ToString();
        if (!string.IsNullOrWhiteSpace(rangeHeader) &&
            TryParseRange(rangeHeader, length, out var start, out var end))
        {
            var count = end - start + 1;
            if (start > 0) stream.Seek(start, SeekOrigin.Begin);
            Response.StatusCode = StatusCodes.Status206PartialContent;
            Response.Headers.ContentRange = $"bytes {start}-{end}/{length}";
            Response.ContentLength = count;
            return File(new LimitedStream(stream, count), "video/mp4", enableRangeProcessing: false);
        }

        Response.ContentLength = length;
        return File(stream, "video/mp4", fileName);
    }

    private static bool TryParseRange(string header, long length, out long start, out long end)
    {
        start = 0;
        end = length > 0 ? length - 1 : 0;
        if (length <= 0) return false;
        // bytes=start-end | bytes=start- | bytes=-suffix
        if (!header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) return false;
        var spec = header["bytes=".Length..].Trim();
        var dash = spec.IndexOf('-');
        if (dash < 0) return false;
        var left = spec[..dash];
        var right = spec[(dash + 1)..];
        if (string.IsNullOrEmpty(left))
        {
            if (!long.TryParse(right, out var suffix) || suffix <= 0) return false;
            start = Math.Max(0, length - suffix);
            end = length - 1;
            return true;
        }

        if (!long.TryParse(left, out start) || start < 0 || start >= length) return false;
        if (string.IsNullOrEmpty(right))
        {
            end = length - 1;
        }
        else if (!long.TryParse(right, out end) || end < start)
        {
            return false;
        }
        else
        {
            end = Math.Min(end, length - 1);
        }

        return true;
    }

    /// <summary>Reads at most <see cref="_remaining"/> bytes from an underlying stream.</summary>
    private sealed class LimitedStream : Stream
    {
        private readonly Stream _inner;
        private long _remaining;

        public LimitedStream(Stream inner, long remaining)
        {
            _inner = inner;
            _remaining = remaining;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_remaining <= 0) return 0;
            var toRead = (int)Math.Min(count, _remaining);
            var read = _inner.Read(buffer, offset, toRead);
            _remaining -= read;
            return read;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_remaining <= 0) return 0;
            var toRead = (int)Math.Min(count, _remaining);
            var read = await _inner.ReadAsync(buffer.AsMemory(offset, toRead), cancellationToken);
            _remaining -= read;
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_remaining <= 0) return 0;
            var slice = buffer[..(int)Math.Min(buffer.Length, _remaining)];
            var read = await _inner.ReadAsync(slice, cancellationToken);
            _remaining -= read;
            return read;
        }

        public override void Flush() => _inner.Flush();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing) _inner.Dispose();
            base.Dispose(disposing);
        }
    }
}

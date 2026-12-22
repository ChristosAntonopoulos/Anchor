using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace POS.Api.Http;

/// <summary>
/// Streams a seekable media file with HTTP Range support (206 Partial Content).
/// </summary>
public static class MediaRangeStreamer
{
    public static IActionResult Stream(
        HttpContext http,
        Stream stream,
        string fileName,
        long length,
        string contentType)
    {
        http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        http.Response.Headers.AcceptRanges = "bytes";
        http.Response.ContentType = contentType;

        var rangeHeader = http.Request.Headers.Range.ToString();
        if (!string.IsNullOrWhiteSpace(rangeHeader) &&
            TryParseRange(rangeHeader, length, out var start, out var end))
        {
            var count = end - start + 1;
            if (start > 0) SkipTo(stream, start);
            http.Response.StatusCode = StatusCodes.Status206PartialContent;
            http.Response.Headers.ContentRange = $"bytes {start}-{end}/{length}";
            http.Response.ContentLength = count;
            return new FileStreamResult(new LimitedStream(stream, count), contentType)
            {
                EnableRangeProcessing = false,
            };
        }

        http.Response.ContentLength = length;
        return new FileStreamResult(stream, contentType)
        {
            FileDownloadName = fileName,
            EnableRangeProcessing = false,
        };
    }

    public static bool TryParseRange(string header, long length, out long start, out long end)
    {
        start = 0;
        end = length > 0 ? length - 1 : 0;
        if (length <= 0) return false;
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

    private static void SkipTo(Stream stream, long start)
    {
        if (stream.CanSeek)
        {
            stream.Seek(start, SeekOrigin.Begin);
            return;
        }

        var buffer = new byte[81920];
        var remaining = start;
        while (remaining > 0)
        {
            var read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
            if (read <= 0) break;
            remaining -= read;
        }
    }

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

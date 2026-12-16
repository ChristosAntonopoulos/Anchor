using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using POS.Api.Services;

namespace POS.Api.Controllers;

/// <summary>
/// Publishes and downloads the Windows desktop agent zip hosted on K8s.
/// </summary>
[ApiController]
[Route("api/desktop/release")]
[Tags("Desktop")]
public class DesktopReleaseController : ControllerBase
{
    private const long MaxZipBytes = 262_144_000;

    private readonly DesktopReleaseService _releases;
    private readonly IConfiguration _configuration;

    public DesktopReleaseController(DesktopReleaseService releases, IConfiguration configuration)
    {
        _releases = releases;
        _configuration = configuration;
    }

    /// <summary>Current published desktop release JSON. 204 when none yet.</summary>
    [HttpGet]
    public async Task<IActionResult> GetCurrent(CancellationToken cancellationToken)
    {
        var current = await _releases.GetCurrentAsync(cancellationToken);
        if (current == null)
        {
            return NoContent();
        }

        return Ok(ToResponse(current));
    }

    /// <summary>Zip bytes for the current desktop release.</summary>
    [HttpGet("download")]
    public async Task<IActionResult> Download(CancellationToken cancellationToken)
    {
        var current = await _releases.GetCurrentAsync(cancellationToken);
        if (current == null)
        {
            return NotFound();
        }

        HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        var stream = await _releases.OpenZipAsync(current.GridFsId, cancellationToken);
        return File(stream, "application/zip", current.FileName);
    }

    /// <summary>Replace the current zip. Requires the deploy-time upload token (same as APK).</summary>
    [HttpPost]
    [RequestSizeLimit(MaxZipBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxZipBytes)]
    public async Task<IActionResult> Publish(
        [FromForm] string version,
        [FromForm] int versionCode,
        IFormFile? zip,
        CancellationToken cancellationToken)
    {
        var expectedToken = _configuration["AppRelease:UploadToken"];
        if (string.IsNullOrWhiteSpace(expectedToken))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Desktop updates are not configured."
            });
        }

        if (!TokenMatches(expectedToken, Request.Headers["X-Release-Token"].ToString()))
        {
            return Unauthorized(new { message = "Upload token was rejected." });
        }

        if (!IsVersion(version) || versionCode <= 0)
        {
            return BadRequest(new { message = "Version and versionCode are required." });
        }

        if (zip == null || zip.Length <= 0 || zip.Length > MaxZipBytes)
        {
            return BadRequest(new { message = "A zip file is required." });
        }

        await using var stream = zip.OpenReadStream();
        if (!await HasZipHeaderAsync(stream, cancellationToken))
        {
            return BadRequest(new { message = "The uploaded file is not a zip." });
        }

        try
        {
            var fileName = string.IsNullOrWhiteSpace(zip.FileName)
                ? $"Anchor.Desktop-{version.Trim()}.zip"
                : Path.GetFileName(zip.FileName);
            var published = await _releases.PublishAsync(
                version.Trim(),
                versionCode,
                fileName,
                stream,
                cancellationToken);
            return StatusCode(StatusCodes.Status201Created, ToResponse(published));
        }
        catch (OlderDesktopReleaseException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    private static object ToResponse(DesktopReleaseInfo release) => new
    {
        version = release.Version,
        versionCode = release.VersionCode,
        fileName = release.FileName,
        releasedAt = release.ReleasedAt,
        downloadUrl = "/api/desktop/release/download"
    };

    private static bool TokenMatches(string expected, string provided)
    {
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    private static bool IsVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version) || version.Length > 32)
        {
            return false;
        }

        foreach (var character in version.Trim())
        {
            var allowed = char.IsAsciiLetterOrDigit(character)
                || character is '.' or '_' or '+' or '-';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<bool> HasZipHeaderAsync(Stream stream, CancellationToken cancellationToken)
    {
        if (!stream.CanSeek)
        {
            return false;
        }

        var header = new byte[2];
        var read = await stream.ReadAsync(header, cancellationToken);
        stream.Position = 0;
        return read == 2 && header[0] == 0x50 && header[1] == 0x4B;
    }
}

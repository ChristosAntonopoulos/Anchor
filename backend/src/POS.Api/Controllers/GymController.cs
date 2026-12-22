using Microsoft.AspNetCore.Mvc;
using POS.Api.Http;
using POS.Application.DTOs.Gym;
using POS.Application.Services.Gym;
using POS.Shared.Results;

namespace POS.Api.Controllers;

[ApiController]
[Route("api/gym")]
[Tags("Gym")]
public class GymController : BaseController
{
    private const long MaxVideoBytes = GymVideoService.MaxVideoBytes;

    private readonly GymVideoService _videos;

    public GymController(GymVideoService videos)
    {
        _videos = videos;
    }

    [HttpGet("videos")]
    [ProducesResponseType(typeof(ApiResponse<List<GymVideoDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct)
        => Success(await _videos.ListAsync(ct));

    [HttpGet("videos/{id}")]
    [ProducesResponseType(typeof(ApiResponse<GymVideoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        var video = await _videos.GetAsync(id, ct);
        return video == null ? NotFound(new { message = "Video not found." }) : Success(video);
    }

    [HttpPost("videos")]
    [RequestSizeLimit(MaxVideoBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxVideoBytes)]
    [ProducesResponseType(typeof(ApiResponse<GymVideoDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromForm] string? title,
        [FromForm] string? category,
        [FromForm] string? tags,
        [FromForm] string? difficulty,
        [FromForm] int? durationSec,
        [FromForm] string? description,
        IFormFile? file,
        CancellationToken ct)
    {
        if (file == null || file.Length <= 0)
            return BadRequest(new { message = "An mp4 file is required." });
        if (file.Length > MaxVideoBytes)
            return BadRequest(new { message = "Video is larger than 400 MB." });

        var name = file.FileName ?? "workout.mp4";
        if (!name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) &&
            file.ContentType is not ("video/mp4" or "application/octet-stream"))
        {
            return BadRequest(new { message = "Only mp4 videos are supported." });
        }

        await using var stream = file.OpenReadStream();
        var created = await _videos.CreateAsync(
            title ?? string.Empty,
            category ?? string.Empty,
            SplitTags(tags),
            difficulty ?? string.Empty,
            durationSec ?? 0,
            description ?? string.Empty,
            name,
            file.Length,
            stream,
            ct);
        return CreatedSuccess(created, "Video created");
    }

    [HttpPatch("videos/{id}")]
    [ProducesResponseType(typeof(ApiResponse<GymVideoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Patch(string id, [FromBody] PatchGymVideoRequest request, CancellationToken ct)
    {
        var updated = await _videos.PatchAsync(id, request, ct);
        return updated == null ? NotFound(new { message = "Video not found." }) : Success(updated);
    }

    [HttpDelete("videos/{id}")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var ok = await _videos.DeleteAsync(id, ct);
        return ok ? Success("Video deleted") : NotFound(new { message = "Video not found." });
    }

    /// <summary>
    /// Stream workout video bytes with HTTP Range support (mp4 scrubbing).
    /// </summary>
    [HttpGet("videos/{id}/stream")]
    public async Task<IActionResult> Stream(string id, CancellationToken ct)
    {
        var opened = await _videos.OpenStreamAsync(id, ct);
        if (opened == null) return NotFound();

        var (stream, fileName, length) = opened.Value;
        return MediaRangeStreamer.Stream(HttpContext, stream, fileName, length, "video/mp4");
    }

    private static IEnumerable<string> SplitTags(string? tags)
    {
        if (string.IsNullOrWhiteSpace(tags)) return Array.Empty<string>();
        return tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}

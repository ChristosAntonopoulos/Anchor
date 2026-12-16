using Microsoft.AspNetCore.Mvc;
using POS.Application.DTOs.PhoneLock;
using POS.Application.Services.PhoneLock;
using POS.Shared.Results;

namespace POS.Api.Controllers;

[ApiController]
[Route("api/phone-lock")]
[Tags("PhoneLock")]
public class PhoneLockController : BaseController
{
    private readonly PhoneLockService _service;

    public PhoneLockController(PhoneLockService service)
    {
        _service = service;
    }

    [HttpGet("config")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockConfigDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConfig(CancellationToken ct)
        => Success(await _service.GetConfigAsync(GetUserId(), ct));

    [HttpPut("config")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockConfigDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateConfig([FromBody] UpdatePhoneLockConfigRequest request, CancellationToken ct)
        => Success(await _service.UpdateConfigAsync(GetUserId(), request, ct), "Phone lock config saved");

    [HttpGet("status")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
        => Success(await _service.GetStatusAsync(GetUserId(), ct));

    [HttpPost("lock")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Lock([FromBody] ManualLockRequest? request, CancellationToken ct)
        => Success(await _service.ManualLockAsync(GetUserId(), request ?? new ManualLockRequest(), ct), "Locked");

    [HttpPost("unlock")]
    [ProducesResponseType(typeof(ApiResponse<PhoneLockStatusDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Unlock([FromBody] ManualUnlockRequest? request, CancellationToken ct)
    {
        try
        {
            var body = request ?? new ManualUnlockRequest { Override = true };
            return Success(await _service.ManualUnlockAsync(GetUserId(), body, ct), "Unlocked");
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("allowlist")]
    [ProducesResponseType(typeof(ApiResponse<List<AllowlistEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllowlist(CancellationToken ct)
        => Success(await _service.GetAllowlistAsync(GetUserId(), ct));

    [HttpPut("allowlist")]
    [ProducesResponseType(typeof(ApiResponse<List<AllowlistEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReplaceAllowlist([FromBody] ReplaceAllowlistRequest request, CancellationToken ct)
        => Success(await _service.ReplaceAllowlistAsync(GetUserId(), request, ct), "Allowlist replaced");

    [HttpPost("allowlist")]
    [ProducesResponseType(typeof(ApiResponse<List<AllowlistEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertAllowlist([FromBody] UpsertAllowlistRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.UpsertAllowlistAsync(GetUserId(), request, ct), "Allowlist updated");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("allowlist/{packageName}")]
    [ProducesResponseType(typeof(ApiResponse<List<AllowlistEntryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteAllowlist(string packageName, CancellationToken ct)
        => Success(await _service.RemoveAllowlistAsync(GetUserId(), packageName, ct), "Allowlist entry removed");

    [HttpGet("caps")]
    [ProducesResponseType(typeof(ApiResponse<List<DailyAppCapDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCaps(CancellationToken ct)
        => Success(await _service.GetCapsAsync(GetUserId(), ct));

    [HttpPost("caps")]
    [ProducesResponseType(typeof(ApiResponse<DailyAppCapDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertCap([FromBody] UpsertDailyCapRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.UpsertCapAsync(GetUserId(), request, ct), "Cap saved");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPut("caps/{id}")]
    [ProducesResponseType(typeof(ApiResponse<List<DailyAppCapDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateCap(string id, [FromBody] UpsertDailyCapRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.UpdateCapAsync(GetUserId(), id, request, ct), "Cap updated");
        }
        catch (KeyNotFoundException)
        {
            return NotFound("Cap not found");
        }
    }

    [HttpDelete("caps/{id}")]
    [ProducesResponseType(typeof(ApiResponse<List<DailyAppCapDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteCap(string id, CancellationToken ct)
        => Success(await _service.DeleteCapAsync(GetUserId(), id, ct), "Cap deleted");

    [HttpPost("on-track")]
    [ProducesResponseType(typeof(ApiResponse<OnTrackCheckInDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordOnTrack([FromBody] OnTrackAnswerRequest request, CancellationToken ct)
    {
        try
        {
            return Success(await _service.RecordOnTrackAsync(GetUserId(), request, ct), "Check-in recorded");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("on-track/log")]
    [ProducesResponseType(typeof(ApiResponse<List<OnTrackCheckInDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> OnTrackLog([FromQuery] string? date, CancellationToken ct)
        => Success(await _service.GetOnTrackLogAsync(GetUserId(), date, ct));

    [HttpGet("on-track/score")]
    [ProducesResponseType(typeof(ApiResponse<OnTrackScoreDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> OnTrackScore([FromQuery] string? date, CancellationToken ct)
        => Success(await _service.GetOnTrackScoreAsync(GetUserId(), date, ct));

    [HttpPost("usage/report")]
    [ProducesResponseType(typeof(ApiResponse<UsageVsCapDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReportUsage([FromBody] UsageReportRequest request, CancellationToken ct)
        => Success(await _service.ReportUsageAsync(GetUserId(), request, ct), "Usage reported");

    [HttpGet("usage")]
    [ProducesResponseType(typeof(ApiResponse<UsageVsCapDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsage([FromQuery] string? date, CancellationToken ct)
        => Success(await _service.GetUsageAsync(GetUserId(), date, ct));
}

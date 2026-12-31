using Microsoft.AspNetCore.Mvc;
using POS.Application.DTOs.Steps;
using POS.Application.Services.Steps;
using POS.Shared.Results;

namespace POS.Api.Controllers;

/// <summary>
/// Daily step totals and the user's daily goal.
/// </summary>
[ApiController]
[Route("api/steps")]
[Tags("Steps")]
public class StepsController : BaseController
{
    private readonly StepsService _steps;

    public StepsController(StepsService steps)
    {
        _steps = steps;
    }

    /// <summary>Daily totals from/to (YYYY-MM-DD). Defaults to the last 30 local days.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<StepsRangeDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? from, [FromQuery] string? to, CancellationToken ct)
        => Success(await _steps.ListAsync(GetUserId(), from, to, ct));

    /// <summary>Today's steps versus the stored daily goal.</summary>
    [HttpGet("today")]
    [ProducesResponseType(typeof(ApiResponse<StepsTodayDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Today(CancellationToken ct)
        => Success(await _steps.TodayAsync(GetUserId(), ct));

    /// <summary>Upsert one day's total.</summary>
    [HttpPost("report")]
    [ProducesResponseType(typeof(ApiResponse<DailyStepDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Report([FromBody] ReportStepsRequest request, CancellationToken ct)
        => Success(await _steps.ReportAsync(GetUserId(), request, ct), "Steps saved");

    /// <summary>Daily goal (default 8000).</summary>
    [HttpGet("settings")]
    [ProducesResponseType(typeof(ApiResponse<StepsSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
        => Success(await _steps.GetSettingsAsync(GetUserId(), ct));

    /// <summary>Update daily goal.</summary>
    [HttpPut("settings")]
    [ProducesResponseType(typeof(ApiResponse<StepsSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdateStepsSettingsRequest request, CancellationToken ct)
        => Success(await _steps.UpdateSettingsAsync(GetUserId(), request, ct), "Steps settings saved");
}

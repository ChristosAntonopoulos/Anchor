using Microsoft.AspNetCore.Mvc;
using POS.Application.DTOs.UrgeRescue;
using POS.Application.Services.UrgeRescue;
using POS.Shared.Results;

namespace POS.Api.Controllers;

/// <summary>
/// One-tap Urge Rescue: configurable why, win logging, nightly streak.
/// </summary>
[ApiController]
[Route("api/urge-rescue")]
[Tags("UrgeRescue")]
public class UrgeRescueController : BaseController
{
    private readonly UrgeRescueService _urgeRescue;

    public UrgeRescueController(UrgeRescueService urgeRescue)
    {
        _urgeRescue = urgeRescue;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<UrgeRescueSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Summary([FromQuery] string? localDate, CancellationToken ct)
        => Success(await _urgeRescue.GetSummaryAsync(GetUserId(), localDate, ct));

    [HttpGet("settings")]
    [ProducesResponseType(typeof(ApiResponse<UrgeRescueSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
        => Success(await _urgeRescue.GetSettingsAsync(GetUserId(), ct));

    [HttpPut("settings")]
    [ProducesResponseType(typeof(ApiResponse<UrgeRescueSettingsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateUrgeRescueSettingsRequest request,
        CancellationToken ct)
    {
        return Success(await _urgeRescue.UpdateSettingsAsync(GetUserId(), request, ct), "Urge Rescue settings saved");
    }

    [HttpGet("wins")]
    [ProducesResponseType(typeof(ApiResponse<List<UrgeRescueWinDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListWins(CancellationToken ct)
        => Success(await _urgeRescue.ListWinsAsync(GetUserId(), ct));

    [HttpPost("wins")]
    [ProducesResponseType(typeof(ApiResponse<UrgeRescueWinDto>), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateWin(
        [FromBody] CreateUrgeRescueWinRequest? request,
        CancellationToken ct)
    {
        var created = await _urgeRescue.CreateWinAsync(GetUserId(), request ?? new CreateUrgeRescueWinRequest(), ct);
        return CreatedSuccess(created, "Urge Rescue win logged");
    }
}

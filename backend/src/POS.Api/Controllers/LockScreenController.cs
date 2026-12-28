using Microsoft.AspNetCore.Mvc;
using POS.Application.DTOs.LockScreen;
using POS.Application.Services.LockScreen;
using POS.Shared.Results;

namespace POS.Api.Controllers;

/// <summary>
/// Lock-screen quotes and inactivity timeout. Quotes are data; seed the curated 100 when empty.
/// </summary>
[ApiController]
[Route("api/lock-screen")]
[Tags("LockScreen")]
public class LockScreenController : BaseController
{
    private readonly LockScreenQuoteService _quotes;

    public LockScreenController(LockScreenQuoteService quotes)
    {
        _quotes = quotes;
    }

    /// <summary>List quotes (seeds the curated catalog when the store is empty).</summary>
    [HttpGet("quotes")]
    [ProducesResponseType(typeof(ApiResponse<LockScreenQuoteCatalogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct)
        => Success(await _quotes.ListAsync(GetUserId(), ct));

    /// <summary>Get one quote by id.</summary>
    [HttpGet("quotes/{id}")]
    [ProducesResponseType(typeof(ApiResponse<LockScreenQuoteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(string id, CancellationToken ct)
    {
        var quote = await _quotes.GetByIdAsync(id, GetUserId(), ct);
        return quote == null ? NotFound("Quote not found") : Success(quote);
    }

    /// <summary>Add a quote.</summary>
    [HttpPost("quotes")]
    [ProducesResponseType(typeof(ApiResponse<LockScreenQuoteDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateLockScreenQuoteRequest request, CancellationToken ct)
    {
        var created = await _quotes.CreateAsync(GetUserId(), request, ct);
        return CreatedSuccess(created, "Quote created");
    }

    /// <summary>Replace a quote's text and author.</summary>
    [HttpPut("quotes/{id}")]
    [ProducesResponseType(typeof(ApiResponse<LockScreenQuoteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Replace(
        string id,
        [FromBody] ReplaceLockScreenQuoteRequest request,
        CancellationToken ct)
        => Success(await _quotes.ReplaceAsync(id, GetUserId(), request, ct), "Quote updated");

    /// <summary>Delete a quote.</summary>
    [HttpDelete("quotes/{id}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await _quotes.DeleteAsync(id, GetUserId(), ct);
        return Success("Quote deleted");
    }

    /// <summary>Lock-face inactivity timeout.</summary>
    [HttpGet("settings")]
    [ProducesResponseType(typeof(ApiResponse<LockScreenSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
        => Success(await _quotes.GetSettingsAsync(GetUserId(), ct));

    /// <summary>Update lock-face inactivity timeout (clamped 10–60s).</summary>
    [HttpPut("settings")]
    [ProducesResponseType(typeof(ApiResponse<LockScreenSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateLockScreenSettingsRequest request,
        CancellationToken ct)
        => Success(await _quotes.UpdateSettingsAsync(GetUserId(), request, ct), "Lock screen settings saved");
}

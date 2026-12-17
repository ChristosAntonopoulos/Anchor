using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using POS.Api.Services;
using POS.Shared.Results;
using Swashbuckle.AspNetCore.Annotations;

namespace POS.Api.Controllers;

/// <summary>Desktop pin dock: CRUD + reorder (device key via /api/desktop* middleware).</summary>
[ApiController]
[Tags("Desktop")]
public class DesktopPinsController : BaseController
{
    private readonly DesktopPinsStore _store;

    public DesktopPinsController(DesktopPinsStore store) => _store = store;

    [HttpGet("/api/desktop/pins")]
    [SwaggerOperation(OperationId = "Desktop_GetPins", Summary = "Get desktop pin set")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<IActionResult> GetPins(
        [FromQuery] int? since = null,
        CancellationToken ct = default)
    {
        var (set, etag) = await _store.GetAsync(GetUserId(), ct);
        if (Request.Headers.TryGetValue("If-None-Match", out var inm)
            && string.Equals(inm.ToString(), etag, StringComparison.Ordinal))
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        if (since is int rev
            && set.TryGetProperty("revision", out var r)
            && r.ValueKind == JsonValueKind.Number
            && r.GetInt32() <= rev)
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        Response.Headers.ETag = etag;
        return Success(JsonSerializer.Deserialize<object>(set.GetRawText())!);
    }

    [HttpPut("/api/desktop/pins")]
    [SwaggerOperation(OperationId = "Desktop_PutPins", Summary = "Replace desktop pin set")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> PutPins(
        [FromBody] JsonElement body,
        [FromQuery] int? revision = null,
        CancellationToken ct = default)
    {
        var result = await _store.PutAsync(GetUserId(), body, revision, ct);
        if (result == null)
            return Conflict(ApiResponse.ErrorResponse("Pin set revision conflict"));

        var (set, etag) = result.Value;
        Response.Headers.ETag = etag;
        return Success(JsonSerializer.Deserialize<object>(set.GetRawText())!);
    }

    [HttpPost("/api/desktop/pins")]
    [SwaggerOperation(OperationId = "Desktop_PostPin", Summary = "Append a desktop pin")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> PostPin([FromBody] JsonElement body, CancellationToken ct)
    {
        var (set, etag) = await _store.AppendAsync(GetUserId(), body, ct);
        Response.Headers.ETag = etag;
        return Success(JsonSerializer.Deserialize<object>(set.GetRawText())!);
    }

    [HttpPatch("/api/desktop/pins/{id}")]
    [SwaggerOperation(OperationId = "Desktop_PatchPin", Summary = "Patch a desktop pin")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PatchPin(string id, [FromBody] JsonElement body, CancellationToken ct)
    {
        var result = await _store.PatchAsync(GetUserId(), id, body, ct);
        if (result == null)
            return NotFound(ApiResponse.ErrorResponse("Pin not found"));

        var (set, etag) = result.Value;
        Response.Headers.ETag = etag;
        return Success(JsonSerializer.Deserialize<object>(set.GetRawText())!);
    }

    [HttpDelete("/api/desktop/pins/{id}")]
    [SwaggerOperation(OperationId = "Desktop_DeletePin", Summary = "Delete a desktop pin")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePin(string id, CancellationToken ct)
    {
        var result = await _store.DeleteAsync(GetUserId(), id, ct);
        if (result == null)
            return NotFound(ApiResponse.ErrorResponse("Pin not found"));

        var (set, etag) = result.Value;
        Response.Headers.ETag = etag;
        return Success(JsonSerializer.Deserialize<object>(set.GetRawText())!);
    }

    [HttpPut("/api/desktop/pins/reorder")]
    [SwaggerOperation(OperationId = "Desktop_ReorderPins", Summary = "Reorder desktop pins")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ReorderPins([FromBody] JsonElement body, CancellationToken ct)
    {
        var ids = new List<string>();
        if (body.TryGetProperty("ids", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in arr.EnumerateArray())
            {
                if (el.ValueKind == JsonValueKind.String)
                {
                    var s = el.GetString();
                    if (!string.IsNullOrWhiteSpace(s)) ids.Add(s!);
                }
            }
        }

        var result = await _store.ReorderAsync(GetUserId(), ids, ct);
        if (result == null)
            return NotFound(ApiResponse.ErrorResponse("Pin set not found"));

        var (set, etag) = result.Value;
        Response.Headers.ETag = etag;
        return Success(JsonSerializer.Deserialize<object>(set.GetRawText())!);
    }
}

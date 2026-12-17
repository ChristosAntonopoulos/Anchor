using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using POS.Api.Services;
using POS.Shared.Results;
using Swashbuckle.AspNetCore.Annotations;

namespace POS.Api.Controllers;

/// <summary>Server-driven desktop shell: layout, widget registry, shell-config.</summary>
[ApiController]
[Tags("Desktop")]
public class DesktopShellController : BaseController
{
    private readonly DesktopShellStore _store;

    public DesktopShellController(DesktopShellStore store) => _store = store;

    [HttpGet("/api/desktop/layout")]
    [SwaggerOperation(OperationId = "Desktop_GetLayout", Summary = "Get desktop layout")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<IActionResult> GetLayout(
        [FromQuery] int? since = null,
        CancellationToken ct = default)
    {
        var (layout, etag) = await _store.GetLayoutAsync(GetUserId(), ct);
        if (Request.Headers.TryGetValue("If-None-Match", out var inm)
            && string.Equals(inm.ToString(), etag, StringComparison.Ordinal))
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        if (since is int rev
            && layout.TryGetProperty("revision", out var r)
            && r.ValueKind == JsonValueKind.Number
            && r.GetInt32() <= rev)
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        Response.Headers.ETag = etag;
        return Success(JsonSerializer.Deserialize<object>(layout.GetRawText())!);
    }

    [HttpPut("/api/desktop/layout")]
    [SwaggerOperation(OperationId = "Desktop_PutLayout", Summary = "Replace desktop layout")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> PutLayout(
        [FromBody] JsonElement body,
        [FromQuery] int? revision = null,
        CancellationToken ct = default)
    {
        var result = await _store.PutLayoutAsync(GetUserId(), body, revision, ct);
        if (result == null)
            return Conflict(ApiResponse.ErrorResponse("Layout revision conflict"));

        var (layout, etag) = result.Value;
        Response.Headers.ETag = etag;
        return Success(JsonSerializer.Deserialize<object>(layout.GetRawText())!);
    }

    [HttpGet("/api/desktop/widgets")]
    [SwaggerOperation(OperationId = "Desktop_GetWidgets", Summary = "Desktop widget registry")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public IActionResult GetWidgets() => Success(DesktopShellStore.WidgetRegistry());

    [HttpGet("/api/desktop/shell-config")]
    [SwaggerOperation(OperationId = "Desktop_GetShellConfig", Summary = "Get desktop shell config")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetShellConfig(CancellationToken ct)
    {
        var cfg = await _store.GetShellConfigAsync(GetUserId(), ct);
        return Success(JsonSerializer.Deserialize<object>(cfg.GetRawText())!);
    }

    [HttpPut("/api/desktop/shell-config")]
    [SwaggerOperation(OperationId = "Desktop_PutShellConfig", Summary = "Replace desktop shell config")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    public async Task<IActionResult> PutShellConfig([FromBody] JsonElement body, CancellationToken ct)
    {
        var cfg = await _store.PutShellConfigAsync(GetUserId(), body, ct);
        return Success(JsonSerializer.Deserialize<object>(cfg.GetRawText())!);
    }
}

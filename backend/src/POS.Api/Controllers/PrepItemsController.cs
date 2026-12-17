using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using POS.Application.DTOs.Prep;
using POS.Application.Services.Prep;
using POS.Shared.Results;

namespace POS.Api.Controllers;

[ApiController]
[Route("api/prep-items")]
[Tags("Prep")]
public class PrepItemsController : BaseController
{
    private readonly PrepItemService _prep;

    public PrepItemsController(PrepItemService prep)
    {
        _prep = prep;
    }

    [HttpGet]
    [SwaggerOperation(OperationId = "PrepItems_List", Summary = "List prep items with daily tick state")]
    [ProducesResponseType(typeof(ApiResponse<PrepListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] string? date = null, CancellationToken ct = default)
        => Success(await _prep.ListAsync(GetUserId(), date, ct));

    [HttpPost]
    [SwaggerOperation(OperationId = "PrepItems_Create", Summary = "Create a prep item")]
    [ProducesResponseType(typeof(ApiResponse<PrepItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Create([FromBody] CreatePrepItemRequest request, CancellationToken ct = default)
        => Success(await _prep.CreateAsync(GetUserId(), request, ct), "Prep item created");

    [HttpPatch("{id}")]
    [SwaggerOperation(OperationId = "PrepItems_Patch", Summary = "Update prep item and/or today's tick")]
    [ProducesResponseType(typeof(ApiResponse<PrepItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Patch(
        string id,
        [FromBody] UpdatePrepItemRequest request,
        [FromQuery] string? date = null,
        CancellationToken ct = default)
        => Success(await _prep.UpdateAsync(GetUserId(), id, request, date, ct), "Prep item updated");

    [HttpDelete("{id}")]
    [SwaggerOperation(OperationId = "PrepItems_Delete", Summary = "Delete a prep item")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var deleted = await _prep.DeleteAsync(GetUserId(), id, ct);
        return deleted ? Success("Prep item deleted") : NotFound("Prep item not found");
    }

    [HttpPost("reorder")]
    [SwaggerOperation(OperationId = "PrepItems_Reorder", Summary = "Reorder prep items")]
    [ProducesResponseType(typeof(ApiResponse<PrepListDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reorder([FromBody] ReorderPrepItemsRequest request, CancellationToken ct = default)
        => Success(await _prep.ReorderAsync(GetUserId(), request, ct));
}

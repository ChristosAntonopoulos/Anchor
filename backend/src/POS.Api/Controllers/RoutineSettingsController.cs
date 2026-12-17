using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using POS.Application.DTOs.Routine;
using POS.Application.Services.Routine;
using POS.Shared.Results;

namespace POS.Api.Controllers;

[ApiController]
[Route("api/routine-settings")]
[Tags("Routines")]
public class RoutineSettingsController : BaseController
{
    private readonly RoutineSettingsService _settings;

    public RoutineSettingsController(RoutineSettingsService settings)
    {
        _settings = settings;
    }

    [HttpGet]
    [SwaggerOperation(OperationId = "RoutineSettings_Get", Summary = "Get routine player settings")]
    [ProducesResponseType(typeof(ApiResponse<RoutineSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct = default)
        => Success(await _settings.GetAsync(GetUserId(), ct));

    [HttpPut]
    [SwaggerOperation(OperationId = "RoutineSettings_Put", Summary = "Update routine player settings")]
    [ProducesResponseType(typeof(ApiResponse<RoutineSettingsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Put([FromBody] UpdateRoutineSettingsRequest request, CancellationToken ct = default)
        => Success(await _settings.UpdateAsync(GetUserId(), request, ct), "Routine settings updated");
}

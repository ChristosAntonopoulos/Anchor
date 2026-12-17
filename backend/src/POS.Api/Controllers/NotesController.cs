using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using POS.Application.DTOs.Notes;
using POS.Application.Services.Notes;
using POS.Shared.Results;

namespace POS.Api.Controllers;

/// <summary>
/// Notes CRUD — free-form notes with optional task link and source filter.
/// </summary>
[ApiController]
[Route("api/notes")]
[Tags("Notes")]
public class NotesController : BaseController
{
    private readonly NoteService _notes;

    public NotesController(NoteService notes)
    {
        _notes = notes;
    }

    /// <summary>
    /// List notes. Optional filters: from/to (localDate YYYY-MM-DD), source, linkedTaskId.
    /// </summary>
    [HttpGet]
    [SwaggerOperation(OperationId = "Notes_List", Summary = "List notes (from/to/source/linkedTaskId)")]
    [ProducesResponseType(typeof(ApiResponse<List<NoteDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? from = null,
        [FromQuery] string? to = null,
        [FromQuery] string? source = null,
        [FromQuery] string? linkedTaskId = null)
    {
        var items = await _notes.ListAsync(GetUserId(), from, to, source, linkedTaskId);
        return Success(items);
    }

    /// <summary>Get a note by id.</summary>
    [HttpGet("{id}")]
    [SwaggerOperation(OperationId = "Notes_Get", Summary = "Get note by id")]
    [ProducesResponseType(typeof(ApiResponse<NoteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(string id)
    {
        var note = await _notes.GetByIdAsync(id, GetUserId());
        return note == null ? NotFound("Note not found") : Success(note);
    }

    /// <summary>Create a note.</summary>
    [HttpPost]
    [SwaggerOperation(OperationId = "Notes_Create", Summary = "Create a note")]
    [ProducesResponseType(typeof(ApiResponse<NoteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateNoteRequest request)
    {
        var note = await _notes.CreateAsync(request, GetUserId());
        return Success(note, "Note created");
    }

    /// <summary>Partial update a note.</summary>
    [HttpPatch("{id}")]
    [SwaggerOperation(OperationId = "Notes_Patch", Summary = "Update a note")]
    [ProducesResponseType(typeof(ApiResponse<NoteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Patch(string id, [FromBody] UpdateNoteRequest request)
    {
        var note = await _notes.UpdateAsync(id, request, GetUserId());
        return Success(note, "Note updated");
    }

    /// <summary>Delete a note.</summary>
    [HttpDelete("{id}")]
    [SwaggerOperation(OperationId = "Notes_Delete", Summary = "Delete a note")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id)
    {
        var deleted = await _notes.DeleteAsync(id, GetUserId());
        return deleted ? Success("Note deleted") : NotFound("Note not found");
    }
}

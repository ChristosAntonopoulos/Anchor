using AutoMapper;
using Microsoft.Extensions.Logging;
using POS.Application.DTOs.Notes;
using POS.Core.Entities.Notes;
using POS.Core.Exceptions;
using POS.Core.Repositories;

namespace POS.Application.Services.Notes;

public class NoteService
{
    private readonly IRepository<Note> _notes;
    private readonly IMapper _mapper;
    private readonly ILogger<NoteService> _logger;

    public NoteService(IRepository<Note> notes, IMapper mapper, ILogger<NoteService> logger)
    {
        _notes = notes;
        _mapper = mapper;
        _logger = logger;
    }

    public async Task<List<NoteDto>> ListAsync(
        string userId,
        string? from = null,
        string? to = null,
        string? source = null,
        string? linkedTaskId = null)
    {
        var items = await _notes.FindAsync(n => n.UserId == userId);

        IEnumerable<Note> query = items;
        if (!string.IsNullOrWhiteSpace(from))
            query = query.Where(n => string.CompareOrdinal(n.LocalDate, from) >= 0);
        if (!string.IsNullOrWhiteSpace(to))
            query = query.Where(n => string.CompareOrdinal(n.LocalDate, to) <= 0);
        if (!string.IsNullOrWhiteSpace(source))
            query = query.Where(n => string.Equals(n.Source, source, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(linkedTaskId))
            query = query.Where(n => n.LinkedTaskId == linkedTaskId);

        var sorted = query
            .OrderByDescending(n => n.LocalDate)
            .ThenByDescending(n => n.CreatedAt)
            .ToList();

        return _mapper.Map<List<NoteDto>>(sorted);
    }

    public async Task<NoteDto?> GetByIdAsync(string id, string userId)
    {
        var note = await _notes.GetByIdAsync(id, userId);
        return note == null ? null : _mapper.Map<NoteDto>(note);
    }

    public async Task<NoteDto> CreateAsync(CreateNoteRequest request, string userId)
    {
        _logger.LogInformation("Creating note for user {UserId}", userId);

        if (string.IsNullOrWhiteSpace(request.Text))
            throw new ValidationException("text", "Text is required");
        if (request.Text.Length > 4000)
            throw new ValidationException("text", "Text cannot exceed 4000 characters");
        if (!DateTime.TryParseExact(request.LocalDate, "yyyy-MM-dd", null,
                System.Globalization.DateTimeStyles.None, out _))
            throw new ValidationException("localDate", "LocalDate must be YYYY-MM-DD");

        var note = new Note
        {
            UserId = userId,
            LocalDate = request.LocalDate,
            Text = request.Text.Trim(),
            Source = string.IsNullOrWhiteSpace(request.Source) ? "manual" : request.Source.Trim(),
            LinkedTaskId = string.IsNullOrWhiteSpace(request.LinkedTaskId) ? null : request.LinkedTaskId.Trim(),
            Tags = request.Tags?.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).ToList()
                   ?? new List<string>(),
        };

        var created = await _notes.CreateAsync(note);
        return _mapper.Map<NoteDto>(created);
    }

    public async Task<NoteDto> UpdateAsync(string id, UpdateNoteRequest request, string userId)
    {
        _logger.LogInformation("Updating note {NoteId} for user {UserId}", id, userId);

        var note = await _notes.GetByIdAsync(id, userId)
                   ?? throw new NotFoundException("Note", id);

        if (request.LocalDate != null)
        {
            if (!DateTime.TryParseExact(request.LocalDate, "yyyy-MM-dd", null,
                    System.Globalization.DateTimeStyles.None, out _))
                throw new ValidationException("localDate", "LocalDate must be YYYY-MM-DD");
            note.LocalDate = request.LocalDate;
        }

        if (request.Text != null)
        {
            if (request.Text.Length > 4000)
                throw new ValidationException("text", "Text cannot exceed 4000 characters");
            note.Text = request.Text.Trim();
        }

        if (request.Source != null)
            note.Source = string.IsNullOrWhiteSpace(request.Source) ? note.Source : request.Source.Trim();

        if (request.ClearLinkedTask)
            note.LinkedTaskId = null;
        else if (request.LinkedTaskId != null)
            note.LinkedTaskId = string.IsNullOrWhiteSpace(request.LinkedTaskId) ? null : request.LinkedTaskId.Trim();

        if (request.Tags != null)
            note.Tags = request.Tags.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).ToList();

        var updated = await _notes.UpdateAsync(note);
        return _mapper.Map<NoteDto>(updated);
    }

    public async Task<bool> DeleteAsync(string id, string userId)
    {
        _logger.LogInformation("Deleting note {NoteId} for user {UserId}", id, userId);
        return await _notes.DeleteAsync(id, userId);
    }
}

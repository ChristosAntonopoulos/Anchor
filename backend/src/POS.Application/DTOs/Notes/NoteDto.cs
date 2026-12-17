using POS.Application.DTOs;

namespace POS.Application.DTOs.Notes;

public class NoteDto : ResponseDto
{
    public string LocalDate { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string Source { get; set; } = "manual";
    public string? LinkedTaskId { get; set; }
    public List<string> Tags { get; set; } = new();
}

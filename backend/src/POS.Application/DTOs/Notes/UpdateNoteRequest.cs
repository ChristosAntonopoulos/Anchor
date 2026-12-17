using System.ComponentModel.DataAnnotations;

namespace POS.Application.DTOs.Notes;

public class UpdateNoteRequest
{
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$", ErrorMessage = "LocalDate must be YYYY-MM-DD")]
    public string? LocalDate { get; set; }

    [StringLength(4000, ErrorMessage = "Text cannot exceed 4000 characters")]
    public string? Text { get; set; }

    [StringLength(64)]
    public string? Source { get; set; }

    /// <summary>Pass empty string to clear the link.</summary>
    public string? LinkedTaskId { get; set; }

    public bool ClearLinkedTask { get; set; }

    public List<string>? Tags { get; set; }
}

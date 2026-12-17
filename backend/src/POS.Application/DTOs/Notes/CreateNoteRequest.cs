using System.ComponentModel.DataAnnotations;

namespace POS.Application.DTOs.Notes;

public class CreateNoteRequest
{
    [Required]
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$", ErrorMessage = "LocalDate must be YYYY-MM-DD")]
    public string LocalDate { get; set; } = string.Empty;

    [Required]
    [StringLength(4000, ErrorMessage = "Text cannot exceed 4000 characters")]
    public string Text { get; set; } = string.Empty;

    [StringLength(64)]
    public string Source { get; set; } = "manual";

    public string? LinkedTaskId { get; set; }

    public List<string>? Tags { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace POS.Application.DTOs.Prep;

public class PrepItemDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int Order { get; set; }
    public bool Enabled { get; set; } = true;
    /// <summary>Whether this item is ticked for the requested (or today) local date.</summary>
    public bool Checked { get; set; }
    public string LocalDate { get; set; } = string.Empty;
}

public class PrepListDto
{
    public string LocalDate { get; set; } = string.Empty;
    public List<PrepItemDto> Items { get; set; } = new();
    public bool AllChecked { get; set; }
}

public class CreatePrepItemRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Title { get; set; } = string.Empty;

    public int? Order { get; set; }

    public bool? Enabled { get; set; }
}

public class UpdatePrepItemRequest
{
    [StringLength(200, MinimumLength = 1)]
    public string? Title { get; set; }

    public int? Order { get; set; }

    public bool? Enabled { get; set; }

    /// <summary>Set today's (or ?date=) tick state when provided.</summary>
    public bool? Checked { get; set; }
}

public class ReorderPrepItemsRequest
{
    [Required]
    [MinLength(1)]
    public List<string> Ids { get; set; } = new();
}

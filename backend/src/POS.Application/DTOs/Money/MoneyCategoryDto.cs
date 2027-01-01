using POS.Application.DTOs;

namespace POS.Application.DTOs.Money;

public class MoneyCategoryDto : ResponseDto
{
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string Group { get; set; } = "want";
    public int SortOrder { get; set; }
    public bool Archived { get; set; }
}

public class CreateMoneyCategoryRequest
{
    public string Name { get; set; } = string.Empty;
    public string? Icon { get; set; }
    public string? Color { get; set; }
    public string Group { get; set; } = "want";
    public int? SortOrder { get; set; }
}

public class UpdateMoneyCategoryRequest
{
    public string? Name { get; set; }
    public string? Icon { get; set; }
    public string? Color { get; set; }
    public string? Group { get; set; }
    public int? SortOrder { get; set; }
    public bool? Archived { get; set; }
}

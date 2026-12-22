namespace POS.Application.DTOs.Gym;

public class GymVideoDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
    public string Difficulty { get; set; } = string.Empty;
    public int DurationSec { get; set; }
    public string Description { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class PatchGymVideoRequest
{
    public string? Title { get; set; }
    public string? Category { get; set; }
    public List<string>? Tags { get; set; }
    public string? Difficulty { get; set; }
    public int? DurationSec { get; set; }
    public string? Description { get; set; }
}

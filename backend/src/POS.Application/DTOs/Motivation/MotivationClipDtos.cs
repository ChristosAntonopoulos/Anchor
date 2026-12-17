namespace POS.Application.DTOs.Motivation;

public class MotivationClipDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public int DurationSec { get; set; }
    public int Order { get; set; }
    public bool Enabled { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PatchMotivationClipRequest
{
    public string? Title { get; set; }
    public int? Order { get; set; }
    public bool? Enabled { get; set; }
}

public class FromUrlMotivationClipRequest
{
    public string Url { get; set; } = string.Empty;
    public string? Title { get; set; }
}

public class ReorderMotivationClipsRequest
{
    public List<string> Ids { get; set; } = new();
}

public class MotivationSettingsDto
{
    /// <summary>Play a random enabled clip as background audio during ACTIVE morning.</summary>
    public bool MorningBackgroundEnabled { get; set; } = true;
}

public class UpdateMotivationSettingsRequest
{
    public bool? MorningBackgroundEnabled { get; set; }
}

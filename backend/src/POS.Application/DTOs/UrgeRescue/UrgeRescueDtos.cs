namespace POS.Application.DTOs.UrgeRescue;

public class UrgeRescueSettingsDto
{
    public string WhyText { get; set; } = string.Empty;
}

public class UpdateUrgeRescueSettingsRequest
{
    public string? WhyText { get; set; }
}

public class CreateUrgeRescueWinRequest
{
    public string? LocalDate { get; set; }
    public string? Source { get; set; }
    public int? DurationSeconds { get; set; }
    public bool? CompletedCountdown { get; set; }
}

public class UrgeRescueWinDto
{
    public string Id { get; set; } = string.Empty;
    public string LocalDate { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public int DurationSeconds { get; set; }
    public bool CompletedCountdown { get; set; }
    public string WhySnapshot { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public int Streak { get; set; }
}

public class UrgeRescueSummaryDto
{
    public string WhyText { get; set; } = string.Empty;
    public int Streak { get; set; }
    public int WinsToday { get; set; }
    public DateTime? LastWinAt { get; set; }
}

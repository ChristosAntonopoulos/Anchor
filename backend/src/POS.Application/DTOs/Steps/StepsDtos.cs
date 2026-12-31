using POS.Application.DTOs;

namespace POS.Application.DTOs.Steps;

public class DailyStepDto : ResponseDto
{
    public string Date { get; set; } = string.Empty;
    public int Steps { get; set; }
    public string Source { get; set; } = string.Empty;
}

public class StepsTodayDto
{
    public string Date { get; set; } = string.Empty;
    public int Steps { get; set; }
    public string? Source { get; set; }
    public int DailyGoal { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class StepsRangeDto
{
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public int DailyGoal { get; set; }
    public List<DailyStepDto> Items { get; set; } = new();
}

public class StepsSettingsDto
{
    public int DailyGoal { get; set; }
}

public class ReportStepsRequest
{
    public string Date { get; set; } = string.Empty;
    public int Steps { get; set; }
    public string Source { get; set; } = string.Empty;
}

public class UpdateStepsSettingsRequest
{
    public int? DailyGoal { get; set; }
}

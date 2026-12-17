using System.ComponentModel.DataAnnotations;

namespace POS.Application.DTOs.Routine;

public class RoutineSettingsDto
{
    public int RoutineReadyCooldownSec { get; set; } = 30;
}

public class UpdateRoutineSettingsRequest
{
    [Range(0, 600)]
    public int? RoutineReadyCooldownSec { get; set; }
}

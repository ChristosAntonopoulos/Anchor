using Microsoft.Extensions.Logging;
using POS.Application.Services.Discipline;
using POS.Application.Services.Prep;
using POS.Core.Constants;
using POS.Infrastructure.Services;

namespace POS.Application.Services.Schedule;

/// <summary>
/// Startup ensure-defaults only. Never overwrites user-saved schedule times or routine steps.
/// </summary>
public class RoutineUnificationMigrator
{
    private readonly ScheduleMaterializationService _materialization;
    private readonly RoutineDefinitionService _routines;
    private readonly HabitDefinitionService _habits;
    private readonly PrepItemService _prep;
    private readonly ILogger<RoutineUnificationMigrator> _logger;

    public RoutineUnificationMigrator(
        ScheduleMaterializationService materialization,
        RoutineDefinitionService routines,
        HabitDefinitionService habits,
        PrepItemService prep,
        ILogger<RoutineUnificationMigrator> logger)
    {
        _materialization = materialization;
        _routines = routines;
        _habits = habits;
        _prep = prep;
        _logger = logger;
    }

    public async Task MigrateAsync(CancellationToken ct = default)
    {
        var userId = AppConstants.DefaultUserId;
        await _routines.EnsureDefaultsAsync(userId, ct);
        await _habits.EnsureDefaultsAsync(userId, ct);
        await _materialization.EnsureDefaultDefinitionsAsync(userId, ct);
        // Seeds default prep items when the collection is empty.
        await _prep.ListAsync(userId, null, ct);
        _logger.LogInformation(
            "Routine/habit/schedule/prep ensure-defaults completed for user {UserId} (seed-if-missing only).",
            userId);
    }
}

using Anchor.Desktop.Core;

namespace Anchor.Desktop;

internal readonly record struct HabitCheckOffResult(bool Ok, string? Error);

/// <summary>
/// POST the existing discipline check endpoint with itemId/blockId from GET /api/discipline.
/// Refreshes the habits widget after success. On failure the caller leaves the row as-is.
/// </summary>
internal sealed class HabitCheckOffService
{
    private readonly ApiClient _api;
    private readonly DataHub _dataHub;

    public HabitCheckOffService(ApiClient api, DataHub dataHub)
    {
        _api = api;
        _dataHub = dataHub;
    }

    public async Task<HabitCheckOffResult> SubmitAsync(
        TodayHabitsParser.Item item,
        CancellationToken ct = default)
    {
        if (!HabitCheckOffPolicy.CanCheck(item))
            return new HabitCheckOffResult(false, HabitCheckOffPolicy.MissingIdNote);

        var posted = await _api.PostRawAsync(
            HabitCheckOffPolicy.CheckPath,
            HabitCheckOffPolicy.BuildBody(item),
            ct).ConfigureAwait(false);

        if (posted.Status is >= 200 and < 300)
        {
            RefreshHabits();
            return new HabitCheckOffResult(true, null);
        }

        return new HabitCheckOffResult(false, HabitCheckOffPolicy.FailureCopy(posted.Status));
    }

    private void RefreshHabits()
    {
        try { _dataHub.RequestRefresh(HabitCheckOffPolicy.DisciplineSource); }
        catch (Exception ex) { AppLog.Error("HabitCheckOff refresh discipline", ex); }
    }
}

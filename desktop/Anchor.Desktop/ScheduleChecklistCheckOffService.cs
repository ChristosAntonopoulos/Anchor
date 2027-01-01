using Anchor.Desktop.Core;

namespace Anchor.Desktop;

internal readonly record struct ScheduleChecklistCheckOffResult(bool Ok, string? Error);

/// <summary>
/// PATCH /api/schedule/{blockId}/checklist/{itemId} with { completed }.
/// Uses existing ApiClient.PatchAsync. Refreshes /api/schedule after success.
/// On failure the caller leaves the item as-is.
/// </summary>
internal sealed class ScheduleChecklistCheckOffService
{
    private readonly ApiClient _api;
    private readonly DataHub _dataHub;

    public ScheduleChecklistCheckOffService(ApiClient api, DataHub dataHub)
    {
        _api = api;
        _dataHub = dataHub;
    }

    public async Task<ScheduleChecklistCheckOffResult> ToggleAsync(
        string blockId,
        TodayScheduleParser.ChecklistItem item,
        CancellationToken ct = default)
    {
        if (!ScheduleChecklistCheckOffPolicy.CanToggle(blockId, item))
            return new ScheduleChecklistCheckOffResult(false, ScheduleChecklistCheckOffPolicy.MissingIdNote);

        var next = ScheduleChecklistCheckOffPolicy.NextCompleted(item);
        var patched = await _api.PatchAsync(
            ScheduleChecklistCheckOffPolicy.PatchPath(blockId, item.Id),
            ScheduleChecklistCheckOffPolicy.BuildBody(next),
            ct).ConfigureAwait(false);

        if (patched != null)
        {
            RefreshSchedule();
            return new ScheduleChecklistCheckOffResult(true, null);
        }

        return new ScheduleChecklistCheckOffResult(
            false,
            ScheduleChecklistCheckOffPolicy.FailureCopy(_api.LastOnline));
    }

    private void RefreshSchedule()
    {
        try { _dataHub.RequestRefresh(ScheduleChecklistCheckOffPolicy.ScheduleSource); }
        catch (Exception ex) { AppLog.Error("ScheduleChecklistCheckOff refresh schedule", ex); }
    }
}

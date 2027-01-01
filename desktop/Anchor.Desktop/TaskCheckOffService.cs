using Anchor.Desktop.Core;

namespace Anchor.Desktop;

internal readonly record struct TaskCheckOffResult(bool Ok, string? Error);

/// <summary>
/// POST /api/Tasks/{id}/complete with body { id } matching the URL.
/// Refreshes today_top3 after success. On failure the caller leaves the row as-is.
/// </summary>
internal sealed class TaskCheckOffService
{
    private readonly ApiClient _api;
    private readonly DataHub _dataHub;

    public TaskCheckOffService(ApiClient api, DataHub dataHub)
    {
        _api = api;
        _dataHub = dataHub;
    }

    public async Task<TaskCheckOffResult> SubmitAsync(
        TodayTop3Parser.Item item,
        CancellationToken ct = default)
    {
        if (item.Done)
            return new TaskCheckOffResult(true, null);

        if (!TaskCheckOffPolicy.HasId(item))
            return new TaskCheckOffResult(false, TaskCheckOffPolicy.MissingIdNote);

        var id = item.Id.Trim();
        var posted = await _api.PostRawAsync(
            TaskCheckOffPolicy.CompletePath(id),
            TaskCheckOffPolicy.BuildBody(id),
            ct).ConfigureAwait(false);

        if (posted.Status is >= 200 and < 300)
        {
            RefreshToday();
            return new TaskCheckOffResult(true, null);
        }

        return new TaskCheckOffResult(false, TaskCheckOffPolicy.FailureCopy(posted.Status));
    }

    private void RefreshToday()
    {
        try { _dataHub.RequestRefresh(TaskCheckOffPolicy.TodaySource); }
        catch (Exception ex) { AppLog.Error("TaskCheckOff refresh today_top3", ex); }
    }
}

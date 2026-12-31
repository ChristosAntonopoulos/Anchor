using Anchor.Desktop.Core;

namespace Anchor.Desktop;

internal readonly record struct QuickAddTaskResult(
    bool Ok,
    bool SavedToInbox,
    string Note,
    string? Error);

/// <summary>
/// POST /api/Tasks with the typed title. Prefers status=today; if the API rejects
/// a full today list, saves inbox and returns a short note. Refreshes today_top3.
/// </summary>
internal sealed class QuickAddTaskService
{
    private readonly ApiClient _api;
    private readonly DataHub _dataHub;

    public QuickAddTaskService(ApiClient api, DataHub dataHub)
    {
        _api = api;
        _dataHub = dataHub;
    }

    public async Task<QuickAddTaskResult> SubmitAsync(
        string? title,
        string? category,
        CancellationToken ct = default)
    {
        if (!QuickAddTaskPolicy.TryNormalizeTitle(title, out var normalized, out var titleError))
            return new QuickAddTaskResult(false, false, string.Empty, titleError);

        if (!QuickAddTaskPolicy.IsAllowedCategory(category))
            return new QuickAddTaskResult(false, false, string.Empty, "Category must be work, leverage, health, or stability");

        var cat = QuickAddTaskPolicy.NormalizeCategory(category);
        var today = await _api.PostRawAsync(
            QuickAddTaskPolicy.CreatePath,
            QuickAddTaskPolicy.BuildBody(normalized, cat, QuickAddTaskPolicy.PreferredStatus),
            ct).ConfigureAwait(false);

        if (today.Status is >= 200 and < 300)
        {
            RefreshToday();
            return new QuickAddTaskResult(true, false, "Added to today", null);
        }

        if (QuickAddTaskPolicy.IsTodayFullRejection(today.Status, today.Message))
        {
            var inbox = await _api.PostRawAsync(
                QuickAddTaskPolicy.CreatePath,
                QuickAddTaskPolicy.BuildBody(normalized, cat, QuickAddTaskPolicy.FallbackStatus),
                ct).ConfigureAwait(false);

            if (inbox.Status is >= 200 and < 300)
            {
                RefreshToday();
                return new QuickAddTaskResult(true, true, QuickAddTaskPolicy.InboxNote, null);
            }

            return Fail(inbox);
        }

        return Fail(today);
    }

    private void RefreshToday()
    {
        try { _dataHub.RequestRefresh(QuickAddTaskPolicy.TodaySource); }
        catch (Exception ex) { AppLog.Error("QuickAdd refresh today_top3", ex); }
    }

    private static QuickAddTaskResult Fail((int Status, System.Text.Json.JsonElement? Body, string? Message) res)
    {
        if (res.Status == 0)
            return new QuickAddTaskResult(false, false, string.Empty, "Can't reach Anchor");
        var error = string.IsNullOrWhiteSpace(res.Message)
            ? "Could not save the task"
            : res.Message;
        return new QuickAddTaskResult(false, false, string.Empty, error);
    }
}

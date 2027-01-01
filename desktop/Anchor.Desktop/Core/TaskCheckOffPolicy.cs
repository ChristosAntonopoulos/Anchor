namespace Anchor.Desktop.Core;

/// <summary>
/// UI-free today-task check-off. Match by id from GET /api/Tasks/today.
/// Open row → POST /api/Tasks/{id}/complete with body { id }. URL id must match
/// body. Already completed is skipped. Never uncomplete. Never fullscreen or TopMost.
/// </summary>
internal static class TaskCheckOffPolicy
{
    public const string TodaySource = "/api/Tasks/today";
    public const string FailureNote = "Could not complete task";
    public const string UnreachableNote = "Can't reach Anchor";
    public const string MissingIdNote = "Task id missing";

    /// <summary>Check-off stays on the existing today card. Never fullscreen or TopMost.</summary>
    public const bool AllowTopmost = false;
    public const bool AllowFullscreen = false;

    public static bool HasId(TodayTop3Parser.Item item) =>
        !string.IsNullOrWhiteSpace(item.Id);

    /// <summary>Open task with an id. Completed rows are not clickable.</summary>
    public static bool CanComplete(TodayTop3Parser.Item item) =>
        HasId(item) && !item.Done;

    /// <summary>
    /// Path relative to apiBaseUrl (.../api). Id in the URL is the same value
    /// sent in the body, URI-escaped for the path segment.
    /// </summary>
    public static string CompletePath(string id) =>
        $"Tasks/{Uri.EscapeDataString(id.Trim())}/complete";

    public static Dictionary<string, object> BuildBody(string id) =>
        new() { ["id"] = id.Trim() };

    public static string FailureCopy(int status) =>
        status == 0 ? UnreachableNote : FailureNote;
}

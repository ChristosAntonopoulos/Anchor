namespace Anchor.Desktop.Core;

/// <summary>
/// UI-free schedule checklist toggle. Match by block id and item id from
/// GET /api/schedule. Open item → PATCH completed true; done → false.
/// No patch when either id is missing. Never fullscreen or TopMost.
/// </summary>
internal static class ScheduleChecklistCheckOffPolicy
{
    public const string ScheduleSource = "/api/schedule";
    public const string FailureNote = "Could not update checklist";
    public const string UnreachableNote = "Can't reach Anchor";
    public const string MissingIdNote = "Checklist id missing";

    /// <summary>Toggle stays on the existing schedule card. Never fullscreen or TopMost.</summary>
    public const bool AllowTopmost = false;
    public const bool AllowFullscreen = false;

    public static bool HasIds(string? blockId, TodayScheduleParser.ChecklistItem item) =>
        !string.IsNullOrWhiteSpace(blockId) && !string.IsNullOrWhiteSpace(item.Id);

    public static bool CanToggle(string? blockId, TodayScheduleParser.ChecklistItem item) =>
        HasIds(blockId, item);

    /// <summary>Open → true; already done → false.</summary>
    public static bool NextCompleted(TodayScheduleParser.ChecklistItem item) =>
        !item.Completed;

    /// <summary>
    /// Path relative to apiBaseUrl (.../api). Ids are URI-escaped path segments.
    /// </summary>
    public static string PatchPath(string blockId, string itemId) =>
        $"schedule/{Uri.EscapeDataString(blockId.Trim())}/checklist/{Uri.EscapeDataString(itemId.Trim())}";

    public static Dictionary<string, object> BuildBody(bool completed) =>
        new() { ["completed"] = completed };

    public static string FailureCopy(bool lastOnline) =>
        lastOnline ? FailureNote : UnreachableNote;
}

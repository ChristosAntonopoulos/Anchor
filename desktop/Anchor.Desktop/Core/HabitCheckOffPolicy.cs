namespace Anchor.Desktop.Core;

/// <summary>
/// UI-free habit check-off rules. Match by itemId/blockId from GET /api/discipline.
/// Open toggle → checked true; done toggle → checked false; counter → increment
/// on the same check endpoint. Never fullscreen or TopMost.
/// </summary>
internal static class HabitCheckOffPolicy
{
    /// <summary>
    /// Existing live write path. AssistantController is routed at api/assistant,
    /// so POST /api/assistant/discipline/check is the check endpoint that already
    /// accepts itemId, blockId, and checked. Counters increment on that same call.
    /// </summary>
    public const string CheckPath = "assistant/discipline/check";
    public const string DisciplineSource = "/api/discipline";
    public const string FailureNote = "Could not update habit";
    public const string UnreachableNote = "Can't reach Anchor";
    public const string MissingIdNote = "Habit id missing";

    /// <summary>Check-off stays on the existing habits card. Never fullscreen or TopMost.</summary>
    public const bool AllowTopmost = false;
    public const bool AllowFullscreen = false;

    public static bool CanCheck(TodayHabitsParser.Item item) =>
        !string.IsNullOrWhiteSpace(item.ItemId) && !string.IsNullOrWhiteSpace(item.BlockId);

    /// <summary>
    /// Toggle body value: open → true, already done → false.
    /// Counters ignore checked and increment by 1, so this returns null.
    /// </summary>
    public static bool? NextChecked(TodayHabitsParser.Item item)
    {
        if (item.Kind == TodayHabitsParser.Kind.Counter) return null;
        return !item.ToggleDone;
    }

    public static Dictionary<string, object> BuildBody(TodayHabitsParser.Item item)
    {
        var body = new Dictionary<string, object>
        {
            ["itemId"] = item.ItemId.Trim(),
            ["blockId"] = item.BlockId.Trim()
        };
        var next = NextChecked(item);
        if (next != null)
            body["checked"] = next.Value;
        return body;
    }

    public static string FailureCopy(int status) =>
        status == 0 ? UnreachableNote : FailureNote;
}

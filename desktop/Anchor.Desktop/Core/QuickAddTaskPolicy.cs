using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// UI-free quick-add rules. Prefer today's focus list; if the API rejects a full
/// today, the caller saves inbox. Titles and categories stay within the Tasks API.
/// </summary>
internal static class QuickAddTaskPolicy
{
    public static readonly string[] Categories = ["work", "leverage", "health", "stability"];

    public const string PreferredStatus = "today";
    public const string FallbackStatus = "inbox";
    public const string CreatePath = "Tasks";
    public const string TodaySource = "/api/Tasks/today";
    public const string InboxNote = "Today is full — saved to inbox";
    public const string OpenTopic = "quick-add.open";
    public const string EditingTopic = "quick-add.editing";
    public const string DismissTopic = "quick-add.dismiss";
    public const int MaxTitleLength = 200;
    public const string DefaultCategory = "work";

    /// <summary>Quick-add is a small normal window/input. Never fullscreen or TopMost.</summary>
    public const bool AllowTopmost = false;
    public const bool AllowFullscreen = false;

    public static bool IsAllowedCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return false;
        foreach (var allowed in Categories)
        {
            if (string.Equals(allowed, category.Trim(), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static string NormalizeCategory(string? category)
    {
        if (!IsAllowedCategory(category)) return DefaultCategory;
        return category!.Trim().ToLowerInvariant();
    }

    public static bool TryNormalizeTitle(string? title, out string normalized, out string error)
    {
        normalized = (title ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            error = "Title is required";
            return false;
        }

        if (normalized.Length > MaxTitleLength)
        {
            error = "Title cannot exceed 200 characters";
            normalized = string.Empty;
            return false;
        }

        error = string.Empty;
        return true;
    }

    public static Dictionary<string, string> BuildBody(string title, string category, string status) => new()
    {
        ["title"] = title,
        ["category"] = NormalizeCategory(category),
        ["status"] = status
    };

    /// <summary>
    /// True when POST /api/Tasks with status=today is rejected because today's
    /// focus list is already at the API cap.
    /// </summary>
    public static bool IsTodayFullRejection(int status, string? message)
    {
        if (status != 400 || string.IsNullOrWhiteSpace(message)) return false;
        if (message.Contains("focus list is full", StringComparison.OrdinalIgnoreCase))
            return true;
        return message.Contains("full", StringComparison.OrdinalIgnoreCase)
            && message.Contains("today", StringComparison.OrdinalIgnoreCase);
    }

    public static string? ReadEnvelopeMessage(JsonElement root)
    {
        if (!JsonUtil.IsObject(root)) return null;
        var message = JsonUtil.TryString(root, "message");
        return string.IsNullOrWhiteSpace(message) ? null : message;
    }

    public static bool IsDismissKey(string? key) =>
        string.Equals(key, "Escape", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "Esc", StringComparison.OrdinalIgnoreCase);
}

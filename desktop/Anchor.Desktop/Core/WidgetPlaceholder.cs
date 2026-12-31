namespace Anchor.Desktop.Core;

/// <summary>
/// Body copy for home widgets before or without displayable data.
/// Loading until the first DataHub callback; unreachable when offline with no payload;
/// otherwise the widget's existing empty-day copy.
/// </summary>
internal static class WidgetPlaceholder
{
    public const string Loading = "Loading…";
    public const string Unreachable = "Can't reach Anchor";

    /// <summary>
    /// Placeholder text, or null when the widget should render loaded content.
    /// </summary>
    public static string? ForBody(
        bool receivedCallback,
        bool hasData,
        bool offline,
        bool isEmpty,
        string emptyCopy)
    {
        if (!receivedCallback)
            return Loading;
        if (!hasData && offline)
            return Unreachable;
        if (!hasData || isEmpty)
            return emptyCopy;
        return null;
    }
}

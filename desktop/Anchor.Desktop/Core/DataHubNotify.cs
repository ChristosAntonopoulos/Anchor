using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>
/// DataHub subscriber delivery. Poll callbacks often Dispatcher.Invoke onto the
/// UI thread. Notify must run after the hub lock is released so a UI Subscribe
/// cannot deadlock against that Invoke and freeze the desktop process.
/// </summary>
internal static class DataHubNotify
{
    public static Action<JsonElement?, bool>[] CopySubscribers(
        IReadOnlyList<Action<JsonElement?, bool>>? subscribers)
    {
        if (subscribers == null || subscribers.Count == 0)
            return Array.Empty<Action<JsonElement?, bool>>();
        var copy = new Action<JsonElement?, bool>[subscribers.Count];
        for (var i = 0; i < subscribers.Count; i++)
            copy[i] = subscribers[i];
        return copy;
    }

    public static void Deliver(
        IReadOnlyList<Action<JsonElement?, bool>>? subscribers,
        JsonElement? data,
        bool offline,
        Action<Exception>? onError = null)
    {
        if (subscribers == null || subscribers.Count == 0) return;
        foreach (var sub in subscribers)
        {
            if (sub == null) continue;
            try { sub(data, offline); }
            catch (Exception ex) { onError?.Invoke(ex); }
        }
    }
}

namespace Anchor.Desktop.Core;

internal sealed class MessageBus
{
    private readonly Dictionary<string, List<Action<object?>>> _subs = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public IDisposable Subscribe(string topic, Action<object?> handler)
    {
        lock (_gate)
        {
            if (!_subs.TryGetValue(topic, out var list))
            {
                list = new List<Action<object?>>();
                _subs[topic] = list;
            }
            list.Add(handler);
        }

        return new Unsub(() =>
        {
            lock (_gate)
            {
                if (_subs.TryGetValue(topic, out var list))
                    list.Remove(handler);
            }
        });
    }

    public void Publish(string topic, object? payload = null)
    {
        Action<object?>[] handlers;
        lock (_gate)
        {
            if (!_subs.TryGetValue(topic, out var list) || list.Count == 0) return;
            handlers = list.ToArray();
        }

        foreach (var h in handlers)
        {
            try { h(payload); }
            catch (Exception ex) { AppLog.Error($"MessageBus {topic}", ex); }
        }
    }

    private sealed class Unsub(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }
}

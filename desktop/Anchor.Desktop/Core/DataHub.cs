using System.Text.Json;

namespace Anchor.Desktop.Core;

/// <summary>One poll loop per data source; ref-counted subscribers; backoff on failure.</summary>
internal sealed class DataHub : IAsyncDisposable
{
    private readonly ApiClient _api;
    private readonly Dictionary<string, SourceState> _sources = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private bool _suspended;
    private TimeSpan _suspendFloor = TimeSpan.FromMinutes(5);

    public DataHub(ApiClient api) => _api = api;

    public IDisposable Subscribe(string source, int refreshSec, Action<JsonElement?, bool> onData)
    {
        SourceState state;
        lock (_gate)
        {
            if (!_sources.TryGetValue(source, out state!))
            {
                state = new SourceState(source);
                _sources[source] = state;
            }

            state.Subscribers.Add(onData);
            state.MinRefreshSec = state.Subscribers.Count == 1
                ? Math.Max(15, refreshSec)
                : Math.Min(state.MinRefreshSec, Math.Max(15, refreshSec));
        }

        if (state.LastValue != null)
        {
            try { onData(state.LastValue.Value, state.Offline); }
            catch (Exception ex) { AppLog.Error($"DataHub deliver {source}", ex); }
        }

        _ = EnsureLoopAsync(state);

        return new Unsub(() =>
        {
            lock (_gate)
            {
                state.Subscribers.Remove(onData);
                if (state.Subscribers.Count == 0)
                {
                    state.Cts.Cancel();
                    _sources.Remove(source);
                }
            }
        });
    }

    /// <summary>Poll a subscribed source now so widgets such as today_top3 refresh after a write.</summary>
    public void RequestRefresh(string source)
    {
        SourceState? state;
        lock (_gate)
        {
            if (!_sources.TryGetValue(source, out state))
                return;
        }

        _ = PollOnceAsync(state);
    }

    public void Suspend()
    {
        _suspended = true;
        AppLog.Info("DataHub suspended");
    }

    public void Resume()
    {
        _suspended = false;
        AppLog.Info("DataHub resumed");
        lock (_gate)
        {
            foreach (var s in _sources.Values)
                _ = EnsureLoopAsync(s);
        }
    }

    private async Task EnsureLoopAsync(SourceState state)
    {
        if (Interlocked.CompareExchange(ref state.LoopRunning, 1, 0) != 0)
            return;

        try
        {
            while (!state.Cts.IsCancellationRequested)
            {
                await PollOnceAsync(state).ConfigureAwait(false);
                var delay = state.Offline
                    ? state.Backoff
                    : TimeSpan.FromSeconds(Math.Max(state.MinRefreshSec, _suspended ? _suspendFloor.TotalSeconds : 0));
                try
                {
                    await Task.Delay(delay, state.Cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
        finally
        {
            Interlocked.Exchange(ref state.LoopRunning, 0);
        }
    }

    private async Task PollOnceAsync(SourceState state)
    {
        var path = state.Source.TrimStart('/');
        if (path.StartsWith("api/", StringComparison.OrdinalIgnoreCase))
            path = path["api/".Length..];

        // Ticket before the GET so a later RequestRefresh wins if this call is slower.
        var ticket = DataHubPollGate.NextTicket(ref state.PollSeq);
        var data = await _api.GetAsync(path).ConfigureAwait(false);
        JsonElement? snapshot;
        bool offline;
        Action<JsonElement?, bool>[] subscribers;
        lock (_gate)
        {
            if (!DataHubPollGate.ShouldApply(ticket, Volatile.Read(ref state.PollSeq)))
                return;

            if (data != null)
            {
                state.LastValue = data;
                state.Offline = false;
                state.Backoff = TimeSpan.FromSeconds(15);
            }
            else
            {
                state.Offline = true;
                var next = Math.Min(state.Backoff.TotalSeconds * 2, 300);
                var jitter = Random.Shared.NextDouble() * 0.2 * next;
                state.Backoff = TimeSpan.FromSeconds(next + jitter);
                AppLog.Info($"DataHub backoff {state.Source} → {state.Backoff.TotalSeconds:0}s");
            }

            snapshot = state.LastValue;
            offline = state.Offline;
            subscribers = DataHubNotify.CopySubscribers(state.Subscribers);
        }

        // Release the hub lock before widget callbacks. Those callbacks may
        // Dispatcher.Invoke; holding _gate across Invoke deadlocks a UI Subscribe.
        DataHubNotify.Deliver(
            subscribers,
            snapshot,
            offline,
            ex => AppLog.Error($"DataHub notify {state.Source}", ex));
    }

    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            foreach (var s in _sources.Values)
                s.Cts.Cancel();
            _sources.Clear();
        }
        return ValueTask.CompletedTask;
    }

    private sealed class SourceState(string source)
    {
        public string Source { get; } = source;
        public List<Action<JsonElement?, bool>> Subscribers { get; } = new();
        public int MinRefreshSec { get; set; } = 120;
        public JsonElement? LastValue { get; set; }
        public bool Offline { get; set; }
        public TimeSpan Backoff { get; set; } = TimeSpan.FromSeconds(15);
        public CancellationTokenSource Cts { get; } = new();
        public int LoopRunning;
        public int PollSeq;
    }

    private sealed class Unsub(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }
}

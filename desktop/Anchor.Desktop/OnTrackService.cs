namespace Anchor.Desktop;

internal sealed class OnTrackService : IDisposable
{
    private readonly ApiClient _api;
    private readonly AppConfig _config;
    private readonly Form _promptOwner = CreatePromptOwner();
    private bool _disposed;
    private DateTime _nextPromptUtc = DateTime.MinValue;
    private string? _pendingPromptId;
    private DateTime _pendingShownUtc;
    private int _missAfterSeconds = 300;
    private bool _enabled;
    private int _intervalMinutes = 30;
    private int _startMinutes = 9 * 60;
    private int _endMinutes = 19 * 60;
    private HashSet<int> _activeDays = new() { 1, 2, 3, 4, 5, 6 };

    public OnTrackService(ApiClient api, AppConfig config)
    {
        _api = api;
        _config = config;
    }

    public void ApplyConfig(System.Text.Json.JsonElement? statusOrConfig)
    {
        try
        {
            if (statusOrConfig is not { } root) return;
            if (!JsonUtil.IsObject(root)) return;
            if (!JsonUtil.TryObject(root, "onTrack", out var ot)) return;

            _enabled = JsonUtil.TryBool(ot, "enabled", out var en) && en;
            if (JsonUtil.TryInt(ot, "intervalMinutes", out var im))
                _intervalMinutes = Math.Max(1, im);
            if (JsonUtil.TryInt(ot, "startMinutes", out var sm))
                _startMinutes = sm;
            if (JsonUtil.TryInt(ot, "endMinutes", out var em))
                _endMinutes = em;
            if (JsonUtil.TryInt(ot, "missAfterSeconds", out var miss))
                _missAfterSeconds = Math.Max(15, miss);
            else
                _missAfterSeconds = 300; // assignment default: 5 min

            _activeDays.Clear();
            if (JsonUtil.TryArray(ot, "activeDays", out var days))
            {
                foreach (var d in JsonUtil.EnumerateArraySafe(days))
                {
                    if (d.ValueKind != System.Text.Json.JsonValueKind.Number) continue;
                    try
                    {
                        if (d.TryGetInt32(out var day))
                            _activeDays.Add(day);
                        else if (d.TryGetDouble(out var dd))
                            _activeDays.Add((int)dd);
                    }
                    catch (InvalidOperationException)
                    {
                        // skip bad element
                    }
                }
            }

            if (_activeDays.Count == 0)
                _activeDays = new HashSet<int> { 0, 1, 2, 3, 4, 5, 6 };
        }
        catch (Exception ex)
        {
            AppLog.Error("OnTrack ApplyConfig", ex);
        }
    }

    public void Tick()
    {
        if (_disposed || !_enabled) return;
        var nowLocal = DateTime.Now;
        var minutes = nowLocal.Hour * 60 + nowLocal.Minute;
        var dow = (int)nowLocal.DayOfWeek;
        if (!_activeDays.Contains(dow)) return;
        if (!InWindow(minutes, _startMinutes, _endMinutes)) return;

        if (_pendingPromptId != null)
        {
            var elapsed = (DateTime.UtcNow - _pendingShownUtc).TotalSeconds;
            if (elapsed >= _missAfterSeconds)
            {
                var missId = _pendingPromptId;
                var shown = _pendingShownUtc;
                _pendingPromptId = null;
                _ = PostAnswerAsync("miss", missId, shown);
                _nextPromptUtc = DateTime.UtcNow.AddMinutes(_intervalMinutes);
            }

            return;
        }

        if (DateTime.UtcNow < _nextPromptUtc) return;
        ShowPrompt();
    }

    private void ShowPrompt()
    {
        _pendingPromptId = Guid.NewGuid().ToString("N");
        _pendingShownUtc = DateTime.UtcNow;
        Chime.Play();

        // Small dark Yes/No dialog owned by a hidden non-TopMost form.
        // Never the lock overlay: that would disable overlay Esc/Dismiss.
        var answer = OnTrackDialog.Show(_promptOwner);
        var id = _pendingPromptId;
        var shown = _pendingShownUtc;
        _pendingPromptId = null;
        _nextPromptUtc = DateTime.UtcNow.AddMinutes(_intervalMinutes);
        _ = PostAnswerAsync(answer, id!, shown);
    }

    private async Task PostAnswerAsync(string answer, string promptId, DateTime shownAtUtc)
    {
        try
        {
            await _api.PostAsync("phone-lock/on-track", new
            {
                answer,
                promptId,
                shownAtUtc,
                deviceId = _config.DeviceId,
                platform = "windows"
            });
        }
        catch (Exception ex)
        {
            AppLog.Error("OnTrack PostAnswer failed", ex);
        }
    }

    private static bool InWindow(int nowMinutes, int start, int end)
    {
        if (start == end) return true;
        if (start < end) return nowMinutes >= start && nowMinutes < end;
        return nowMinutes >= start || nowMinutes < end;
    }

    /// <summary>
    /// Hidden non-TopMost owner so the Yes/No dialog is never modal to the
    /// lock overlay and never inherits a TopMost z-order from it.
    /// </summary>
    internal static Form CreatePromptOwner()
    {
        return new Form
        {
            Text = OnTrackDialogTheme.Title,
            ShowInTaskbar = false,
            FormBorderStyle = FormBorderStyle.FixedToolWindow,
            StartPosition = FormStartPosition.Manual,
            Location = new System.Drawing.Point(-32000, -32000),
            Width = 1,
            Height = 1,
            TopMost = OnTrackDialogTheme.PromptOwnerAllowTopmost,
            ControlBox = false,
            MaximizeBox = false,
            MinimizeBox = false
        };
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _promptOwner.Dispose(); }
        catch (Exception ex) { AppLog.Error("OnTrack prompt owner dispose", ex); }
    }
}

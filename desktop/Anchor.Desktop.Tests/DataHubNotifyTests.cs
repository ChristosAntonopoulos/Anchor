using System.Text.Json;
using Anchor.Desktop;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class DataHubNotifyTests
{
    [Fact]
    public void Copy_subscribers_is_independent_of_later_list_changes()
    {
        var seen = new List<string>();
        var live = new List<Action<JsonElement?, bool>>
        {
            (_, _) => seen.Add("first")
        };

        var copy = DataHubNotify.CopySubscribers(live);
        live.Add((_, _) => seen.Add("second"));
        live.Clear();

        DataHubNotify.Deliver(copy, data: null, offline: true);
        Assert.Equal(new[] { "first" }, seen);
        Assert.Empty(DataHubNotify.CopySubscribers(null));
        Assert.Empty(DataHubNotify.CopySubscribers(Array.Empty<Action<JsonElement?, bool>>()));
    }

    [Fact]
    public void Deliver_isolates_a_failing_subscriber_and_keeps_going()
    {
        var seen = new List<string>();
        Exception? caught = null;
        var subscribers = new Action<JsonElement?, bool>[]
        {
            (_, _) => seen.Add("before"),
            (_, _) => throw new InvalidOperationException("widget boom"),
            (_, offline) => seen.Add(offline ? "after-offline" : "after-online")
        };

        DataHubNotify.Deliver(subscribers, data: null, offline: false, ex => caught = ex);

        Assert.Equal(new[] { "before", "after-online" }, seen);
        Assert.IsType<InvalidOperationException>(caught);
    }

    [Fact]
    public void Deliver_passes_snapshot_and_offline_flag()
    {
        using var doc = JsonDocument.Parse("""{"ok":true}""");
        JsonElement? got = null;
        bool? flag = null;
        DataHubNotify.Deliver(
            new Action<JsonElement?, bool>[] { (data, offline) => { got = data; flag = offline; } },
            doc.RootElement.Clone(),
            offline: true);

        Assert.True(got is { } el && el.GetProperty("ok").GetBoolean());
        Assert.True(flag);
    }

    [Fact]
    public void Newer_poll_ticket_wins_and_stale_payload_is_dropped()
    {
        var latest = 0;
        var first = DataHubPollGate.NextTicket(ref latest);
        var second = DataHubPollGate.NextTicket(ref latest);

        Assert.Equal(1, first);
        Assert.Equal(2, second);
        Assert.False(DataHubPollGate.ShouldApply(first, latest));
        Assert.True(DataHubPollGate.ShouldApply(second, latest));
        Assert.False(DataHubPollGate.ShouldApply(0, latest));
        Assert.False(DataHubPollGate.ShouldApply(second, first));
    }

    [Fact]
    public void Lock_overlay_stays_opt_in_after_datahub_notify_unlock()
    {
        Assert.False(PcSafety.MayShowLockOverlay(
            desktopLockEnforcement: false,
            statusOk: true,
            shouldBlock: true,
            userDismissed: false));
        Assert.True(PcSafety.IsEmergencyExitHotkey(PcSafety.EmergencyExitModifiers, PcSafety.VkQ));
        Assert.True(PcSafety.ShouldStartTrayOnly(noHomeCli: false, safeCli: true, shiftHeld: false));
        Assert.True(HangWatchdogPolicy.HangTimeoutMs >= 10_000);
    }
}

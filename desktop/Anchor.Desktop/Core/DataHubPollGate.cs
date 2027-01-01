namespace Anchor.Desktop.Core;

/// <summary>
/// UI-free DataHub poll ticket. RequestRefresh after a write (today top 3
/// check-off, habit check-off, quick-add) can overlap the in-flight loop GET.
/// Only the latest ticket may publish LastValue or notify widgets, so a slower
/// older payload cannot put a completed row back on the card.
/// </summary>
internal static class DataHubPollGate
{
    public static int NextTicket(ref int latest) => Interlocked.Increment(ref latest);

    public static bool ShouldApply(int ticket, int latest) =>
        ticket > 0 && ticket == latest;
}

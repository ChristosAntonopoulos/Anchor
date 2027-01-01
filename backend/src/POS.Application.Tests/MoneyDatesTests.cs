using POS.Application.Services.Money;
using Xunit;

namespace POS.Application.Tests;

public class MoneyDatesTests
{
    [Fact]
    public void LateUtcEveningIsNextAthensDay()
    {
        var utc = new DateTime(2026, 11, 8, 22, 30, 0, DateTimeKind.Utc);
        Assert.Equal("2026-11-09", MoneyDates.ToAthensDayString(utc));
    }

    [Fact]
    public void NoonUtcStaysSameAthensDay()
    {
        var utc = new DateTime(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal("2026-11-08", MoneyDates.ToAthensDayString(utc));
    }

    [Fact]
    public void ParsesTimestampFromWalletSourceId()
    {
        var ms = new DateTimeOffset(2026, 11, 8, 22, 30, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();
        Assert.True(MoneyDates.TryParseSourceTimestamp($"com.google.android.apps.walletnfcrel:42:{ms}", out var utc));
        Assert.Equal("2026-11-09", MoneyDates.ToAthensDayString(utc));
    }
}

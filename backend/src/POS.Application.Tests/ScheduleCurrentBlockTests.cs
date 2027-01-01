using POS.Core.Schedule;
using Xunit;

namespace POS.Application.Tests;

public class ScheduleCurrentBlockTests
{
    [Fact]
    public void Athens_morning_uses_local_clock_not_utc()
    {
        var athens = TimeZoneInfo.FindSystemTimeZoneById("Europe/Athens");
        var utcNow = new DateTime(2027, 1, 1, 8, 2, 0, DateTimeKind.Utc);

        var local = ScheduleCurrentBlock.LocalTimeOfDay(utcNow, athens);

        Assert.Equal(new TimeSpan(10, 2, 0), local);
        Assert.True(ScheduleCurrentBlock.ContainsLocalTime("09:00", "11:00", local));
        Assert.False(ScheduleCurrentBlock.ContainsLocalTime("09:00", "11:00", utcNow.TimeOfDay));
    }

    [Fact]
    public void Start_is_inclusive_and_end_is_exclusive()
    {
        Assert.True(ScheduleCurrentBlock.ContainsLocalTime("09:00", "11:00", new TimeSpan(9, 0, 0)));
        Assert.True(ScheduleCurrentBlock.ContainsLocalTime("09:00", "11:00", new TimeSpan(10, 59, 0)));
        Assert.False(ScheduleCurrentBlock.ContainsLocalTime("09:00", "11:00", new TimeSpan(11, 0, 0)));
        Assert.False(ScheduleCurrentBlock.ContainsLocalTime("09:00", "11:00", new TimeSpan(8, 59, 0)));
    }

    [Fact]
    public void Invalid_or_missing_times_are_not_active()
    {
        var local = new TimeSpan(10, 0, 0);
        Assert.False(ScheduleCurrentBlock.ContainsLocalTime(null, "11:00", local));
        Assert.False(ScheduleCurrentBlock.ContainsLocalTime("09:00", null, local));
        Assert.False(ScheduleCurrentBlock.ContainsLocalTime("soon", "11:00", local));
        Assert.False(ScheduleCurrentBlock.ContainsLocalTime("09:00", "later", local));
    }
}

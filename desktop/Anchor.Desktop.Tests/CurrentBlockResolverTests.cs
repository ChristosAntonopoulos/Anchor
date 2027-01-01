using System.Text.Json;
using Anchor.Desktop.Core;
using Xunit;

namespace Anchor.Desktop.Tests;

public class CurrentBlockResolverTests
{
    private static readonly DateTimeOffset LocalNow = new(
        2027, 1, 1, 10, 2, 0, TimeSpan.FromHours(2));

    [Fact]
    public void Empty_currentBlock_falls_back_to_containing_schedule_block()
    {
        using var today = JsonDocument.Parse("""
            { "currentBlock": { "id": "", "title": "", "startTime": "", "endTime": "" } }
            """);
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "aaa", "title": "Standup", "startTime": "09:00", "endTime": "09:15" },
              { "id": "bbb", "title": "Deep work", "startTime": "09:00", "endTime": "11:00", "entryAction": "Open the spec" },
              { "id": "ccc", "title": "Review", "startTime": "11:00", "endTime": "11:30" }
            ]
            """);

        var current = CurrentBlockResolver.Resolve(today.RootElement, schedule.RootElement, LocalNow);
        var highlight = CurrentBlockResolver.ResolveScheduleBlock(today.RootElement, schedule.RootElement, LocalNow);

        Assert.NotNull(current);
        Assert.Equal("Deep work", current.Value.Title);
        Assert.Equal("09:00", current.Value.StartTime);
        Assert.Equal("11:00", current.Value.EndTime);
        Assert.Equal("Open the spec", current.Value.EntryAction);
        Assert.Equal("bbb", current.Value.Id);

        Assert.NotNull(highlight);
        Assert.Equal(current.Value.Id, highlight.Value.Id);
        Assert.Equal(current.Value.Title, highlight.Value.Title);
        var blocks = TodayScheduleParser.ParseSchedule(schedule.RootElement);
        Assert.True(TodayScheduleParser.IsCurrent(blocks.Single(b => b.Id == "bbb"), highlight));
        Assert.False(TodayScheduleParser.IsCurrent(blocks.Single(b => b.Id == "aaa"), highlight));
        Assert.False(TodayScheduleParser.IsCurrent(blocks.Single(b => b.Id == "ccc"), highlight));
    }

    [Fact]
    public void Gap_with_no_containing_block_resolves_to_none()
    {
        using var today = JsonDocument.Parse("""
            { "currentBlock": { "id": "", "title": "", "startTime": "", "endTime": "" } }
            """);
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "aaa", "title": "Standup", "startTime": "09:00", "endTime": "09:15" },
              { "id": "ccc", "title": "Review", "startTime": "11:00", "endTime": "11:30" }
            ]
            """);
        var gapNow = new DateTimeOffset(2027, 1, 1, 10, 2, 0, TimeSpan.FromHours(2));

        var current = CurrentBlockResolver.Resolve(today.RootElement, schedule.RootElement, gapNow);
        var highlight = CurrentBlockResolver.ResolveScheduleBlock(today.RootElement, schedule.RootElement, gapNow);

        Assert.Null(current);
        Assert.Null(highlight);
        var blocks = TodayScheduleParser.ParseSchedule(schedule.RootElement);
        Assert.False(TodayScheduleParser.IsCurrent(blocks[0], highlight));
        Assert.False(TodayScheduleParser.IsCurrent(blocks[1], highlight));
    }

    [Fact]
    public void Non_empty_api_currentBlock_wins_over_schedule_clock()
    {
        using var today = JsonDocument.Parse("""
            { "currentBlock": { "id": "ccc", "title": "Review", "startTime": "11:00", "endTime": "11:30" } }
            """);
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "bbb", "title": "Deep work", "startTime": "09:00", "endTime": "11:00" },
              { "id": "ccc", "title": "Review", "startTime": "11:00", "endTime": "11:30" }
            ]
            """);

        var current = CurrentBlockResolver.Resolve(today.RootElement, schedule.RootElement, LocalNow);
        var highlight = CurrentBlockResolver.ResolveScheduleBlock(today.RootElement, schedule.RootElement, LocalNow);

        Assert.NotNull(current);
        Assert.Equal("Review", current.Value.Title);
        Assert.Equal("ccc", current.Value.Id);
        Assert.NotNull(highlight);
        Assert.Equal("ccc", highlight.Value.Id);
        var blocks = TodayScheduleParser.ParseSchedule(schedule.RootElement);
        Assert.False(TodayScheduleParser.IsCurrent(blocks[0], highlight));
        Assert.True(TodayScheduleParser.IsCurrent(blocks[1], highlight));
    }

    [Fact]
    public void Overlapping_blocks_pick_earliest_startTime()
    {
        using var today = JsonDocument.Parse("""{ "date": "2027-01-01" }""");
        using var schedule = JsonDocument.Parse("""
            [
              { "id": "late", "title": "Later overlap", "startTime": "10:00", "endTime": "12:00" },
              { "id": "early", "title": "Earlier overlap", "startTime": "09:30", "endTime": "11:00" }
            ]
            """);

        var current = CurrentBlockResolver.Resolve(today.RootElement, schedule.RootElement, LocalNow);
        var highlight = CurrentBlockResolver.ResolveScheduleBlock(today.RootElement, schedule.RootElement, LocalNow);

        Assert.NotNull(current);
        Assert.Equal("early", current.Value.Id);
        Assert.Equal("Earlier overlap", current.Value.Title);
        Assert.NotNull(highlight);
        Assert.Equal("early", highlight.Value.Id);
        var blocks = TodayScheduleParser.ParseSchedule(schedule.RootElement);
        Assert.True(TodayScheduleParser.IsCurrent(blocks.Single(b => b.Id == "early"), highlight));
        Assert.False(TodayScheduleParser.IsCurrent(blocks.Single(b => b.Id == "late"), highlight));
    }

    [Fact]
    public void Fallback_uses_local_Now_not_utc()
    {
        using var today = JsonDocument.Parse("""
            { "currentBlock": { "id": "", "title": "", "startTime": "", "endTime": "" } }
            """);
        using var schedule = JsonDocument.Parse("""
            [ { "id": "bbb", "title": "Deep work", "startTime": "09:00", "endTime": "11:00" } ]
            """);
        var localNow = new DateTimeOffset(2027, 1, 1, 10, 2, 0, TimeSpan.FromHours(2));
        var utcClock = localNow.UtcDateTime.TimeOfDay;

        Assert.Equal(new TimeSpan(8, 2, 0), utcClock);
        Assert.False(CurrentBlockResolver.ContainsLocalTime("09:00", "11:00", utcClock));

        var current = CurrentBlockResolver.Resolve(today.RootElement, schedule.RootElement, localNow);
        Assert.NotNull(current);
        Assert.Equal("Deep work", current.Value.Title);
    }

    [Fact]
    public void Start_is_inclusive_and_end_is_exclusive()
    {
        Assert.True(CurrentBlockResolver.ContainsLocalTime("09:00", "11:00", new TimeSpan(9, 0, 0)));
        Assert.True(CurrentBlockResolver.ContainsLocalTime("09:00", "11:00", new TimeSpan(10, 59, 0)));
        Assert.False(CurrentBlockResolver.ContainsLocalTime("09:00", "11:00", new TimeSpan(11, 0, 0)));
        Assert.False(CurrentBlockResolver.ContainsLocalTime("09:00", "11:00", new TimeSpan(8, 59, 0)));
    }
}

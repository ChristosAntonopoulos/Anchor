using POS.Application.Services.Steps;
using POS.Core.Exceptions;
using Xunit;

namespace POS.Application.Tests;

public class StepsRulesTests
{
    [Fact]
    public void DefaultGoalIsEightThousand()
    {
        Assert.Equal(8000, StepsRules.DefaultDailyGoal);
        Assert.Equal(8000, StepsRules.ClampDailyGoal(null));
    }

    [Fact]
    public void GoalClampsToSafeRange()
    {
        Assert.Equal(1000, StepsRules.ClampDailyGoal(10));
        Assert.Equal(100_000, StepsRules.ClampDailyGoal(250_000));
        Assert.Equal(12_000, StepsRules.ClampDailyGoal(12_000));
    }

    [Fact]
    public void DateMustBeIsoDay()
    {
        Assert.Equal("2026-12-31", StepsRules.NormalizeDate(" 2026-12-31 "));
        Assert.Throws<ValidationException>(() => StepsRules.NormalizeDate("31/12/2026"));
        Assert.Throws<ValidationException>(() => StepsRules.NormalizeDate(""));
    }

    [Fact]
    public void StepsMustBeInRange()
    {
        Assert.Equal(0, StepsRules.NormalizeSteps(0));
        Assert.Throws<ValidationException>(() => StepsRules.NormalizeSteps(-1));
        Assert.Throws<ValidationException>(() => StepsRules.NormalizeSteps(StepsRules.MaxStepsPerDay + 1));
    }

    [Fact]
    public void SourceMustBeKnown()
    {
        Assert.Equal(StepsRules.SourceHealthConnect, StepsRules.NormalizeSource("Health_Connect"));
        Assert.Equal(StepsRules.SourceStepCounter, StepsRules.NormalizeSource("step_counter"));
        Assert.Throws<ValidationException>(() => StepsRules.NormalizeSource("fitbit"));
    }

    [Fact]
    public void HealthConnectWinsOverStepCounter()
    {
        Assert.True(StepsRules.IncomingWins(null, StepsRules.SourceStepCounter));
        Assert.False(StepsRules.IncomingWins(StepsRules.SourceHealthConnect, StepsRules.SourceStepCounter));
        Assert.True(StepsRules.IncomingWins(StepsRules.SourceStepCounter, StepsRules.SourceHealthConnect));
        Assert.True(StepsRules.IncomingWins(StepsRules.SourceHealthConnect, StepsRules.SourceHealthConnect));
    }

    [Fact]
    public void RangeDefaultsToLastThirtyDaysAndFillsDates()
    {
        var today = new DateTime(2026, 12, 31);
        var (from, to) = StepsRules.NormalizeRange(null, null, today);
        Assert.Equal("2026-12-02", from);
        Assert.Equal("2026-12-31", to);
        Assert.Equal(30, StepsRules.DatesInclusive(from, to).Count);
    }

    [Fact]
    public void RangeRejectsInvertedOrTooLong()
    {
        var today = new DateTime(2026, 12, 31);
        Assert.Throws<ValidationException>(() => StepsRules.NormalizeRange("2026-12-31", "2026-12-01", today));
        Assert.Throws<ValidationException>(() => StepsRules.NormalizeRange("2026-01-01", "2026-12-31", today));
    }
}

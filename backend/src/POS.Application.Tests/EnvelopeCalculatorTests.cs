using POS.Application.Services.Money;
using Xunit;

namespace POS.Application.Tests;

public class EnvelopeCalculatorTests
{
    private static readonly string Groceries = "groc";
    private static readonly string EatingOut = "eat";

    [Fact]
    public void IncomeGoesToAssignThenAssigningReducesIt()
    {
        var result = EnvelopeCalculator.Compute(
            [Groceries, EatingOut],
            [
                Month("2026-12", income: 1000, assigned: new() { [Groceries] = 300, [EatingOut] = 200 }, spent: new())
            ],
            "2026-12");

        Assert.Equal(500, result.ToAssign);
        Assert.Equal(300, result.Categories.Single(c => c.CategoryId == Groceries).Available);
        Assert.Equal(200, result.Categories.Single(c => c.CategoryId == EatingOut).Available);
    }

    [Fact]
    public void SpendDrawsDownItsCategory()
    {
        var result = EnvelopeCalculator.Compute(
            [Groceries],
            [
                Month("2026-12", income: 400, assigned: new() { [Groceries] = 400 }, spent: new() { [Groceries] = 150 })
            ],
            "2026-12");

        Assert.Equal(0, result.ToAssign);
        Assert.Equal(150, result.Categories[0].Spent);
        Assert.Equal(250, result.Categories[0].Available);
    }

    [Fact]
    public void LeftoverStaysInEnvelopeNextMonth()
    {
        var result = EnvelopeCalculator.Compute(
            [Groceries],
            [
                Month("2026-12", income: 400, assigned: new() { [Groceries] = 400 }, spent: new() { [Groceries] = 150 }),
                Month("2027-01", income: 200, assigned: new(), spent: new() { [Groceries] = 50 })
            ],
            "2027-01");

        Assert.Equal(200, result.ToAssign);
        Assert.Equal(250, result.Categories[0].LeftoverIn);
        Assert.Equal(200, result.Categories[0].Available);
    }

    [Fact]
    public void OverspendAtMonthEndStartsNextMonthAtZeroAndHitsToAssign()
    {
        var result = EnvelopeCalculator.Compute(
            [Groceries, EatingOut],
            [
                Month("2026-12", income: 300, assigned: new() { [Groceries] = 100, [EatingOut] = 200 }, spent: new() { [Groceries] = 140 }),
                Month("2027-01", income: 500, assigned: new(), spent: new())
            ],
            "2027-01");

        Assert.Equal(0, result.Categories.Single(c => c.CategoryId == Groceries).LeftoverIn);
        Assert.Equal(200, result.Categories.Single(c => c.CategoryId == EatingOut).LeftoverIn);
        // leftover unassigned from Dec is 0; Jan income 500 minus 40 overspend
        Assert.Equal(460, result.ToAssign);
    }

    [Fact]
    public void UnassignedToAssignRollsForward()
    {
        var result = EnvelopeCalculator.Compute(
            [Groceries],
            [
                Month("2026-12", income: 1000, assigned: new() { [Groceries] = 200 }, spent: new()),
                Month("2027-01", income: 100, assigned: new() { [Groceries] = 50 }, spent: new())
            ],
            "2027-01");

        Assert.Equal(850, result.ToAssign);
        Assert.Equal(250, result.Categories[0].Available);
    }

    private static EnvelopeCalculator.MonthInputs Month(
        string month,
        decimal income,
        Dictionary<string, decimal> assigned,
        Dictionary<string, decimal> spent) =>
        new(month, income, assigned, spent);
}

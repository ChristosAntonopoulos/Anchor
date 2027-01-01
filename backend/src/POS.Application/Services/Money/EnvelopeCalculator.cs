namespace POS.Application.Services.Money;

/// <summary>
/// Zero-based envelope math with month rollover.
/// Leftover stays in the envelope. Overspend at month end starts next month at 0
/// and comes off next month's To assign.
/// </summary>
public static class EnvelopeCalculator
{
    public sealed record MonthInputs(
        string Month,
        decimal Income,
        IReadOnlyDictionary<string, decimal> AssignedByCategory,
        IReadOnlyDictionary<string, decimal> SpentByCategory);

    public sealed record CategoryMonth(
        string CategoryId,
        decimal Assigned,
        decimal Spent,
        decimal Available,
        decimal LeftoverIn);

    public sealed record MonthResult(
        string Month,
        decimal ToAssign,
        decimal TotalSpent,
        decimal TotalIncome,
        IReadOnlyList<CategoryMonth> Categories);

    public static MonthResult Compute(
        IReadOnlyList<string> categoryIds,
        IReadOnlyList<MonthInputs> monthsInOrder,
        string targetMonth)
    {
        var leftoverByCategory = categoryIds.ToDictionary(id => id, _ => 0m);
        decimal leftoverToAssign = 0m;
        decimal previousOverspend = 0m;
        MonthResult? last = null;

        foreach (var month in monthsInOrder)
        {
            var assignedTotal = month.AssignedByCategory.Values.Sum();
            var toAssign = leftoverToAssign + month.Income - assignedTotal - previousOverspend;

            var categories = new List<CategoryMonth>(categoryIds.Count);
            var nextLeftover = new Dictionary<string, decimal>(categoryIds.Count);
            decimal overspend = 0m;
            decimal totalSpent = 0m;

            foreach (var categoryId in categoryIds)
            {
                var assigned = month.AssignedByCategory.GetValueOrDefault(categoryId);
                var spent = month.SpentByCategory.GetValueOrDefault(categoryId);
                var leftoverIn = leftoverByCategory.GetValueOrDefault(categoryId);
                var available = leftoverIn + assigned - spent;
                totalSpent += spent;
                categories.Add(new CategoryMonth(categoryId, assigned, spent, available, leftoverIn));

                if (available > 0)
                {
                    nextLeftover[categoryId] = available;
                }
                else
                {
                    nextLeftover[categoryId] = 0m;
                    if (available < 0)
                    {
                        overspend += -available;
                    }
                }
            }

            last = new MonthResult(month.Month, toAssign, totalSpent, month.Income, categories);
            if (month.Month == targetMonth)
            {
                return last;
            }

            leftoverByCategory = nextLeftover;
            leftoverToAssign = toAssign;
            previousOverspend = overspend;
        }

        return last ?? new MonthResult(targetMonth, 0m, 0m, 0m, categoryIds.Select(id =>
            new CategoryMonth(id, 0m, 0m, 0m, 0m)).ToList());
    }

    public static IReadOnlyList<string> MonthsInclusive(string fromMonth, string toMonth)
    {
        if (string.CompareOrdinal(fromMonth, toMonth) > 0)
        {
            return [toMonth];
        }

        var months = new List<string>();
        var cursor = fromMonth;
        while (string.CompareOrdinal(cursor, toMonth) <= 0)
        {
            months.Add(cursor);
            cursor = MoneyDates.NextMonth(cursor);
        }

        return months;
    }
}

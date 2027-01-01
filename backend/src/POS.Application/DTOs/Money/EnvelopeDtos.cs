namespace POS.Application.DTOs.Money;

public class EnvelopeMonthDto
{
    public string Month { get; set; } = string.Empty;
    public decimal ToAssign { get; set; }
    public decimal TotalSpent { get; set; }
    public decimal TotalIncome { get; set; }
    public List<EnvelopeCategoryDto> Envelopes { get; set; } = new();
    public List<WalletSpendDto> Uncategorised { get; set; } = new();
    public List<WalletSpendDto> Spends { get; set; } = new();
    public List<MoneyCategoryDto> Categories { get; set; } = new();
    public List<string> RecentCategoryIds { get; set; } = new();
    public List<string> MostUsedCategoryIds { get; set; } = new();
}

public class EnvelopeCategoryDto
{
    public string CategoryId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string Group { get; set; } = "want";
    public int SortOrder { get; set; }
    public bool Archived { get; set; }
    public decimal Assigned { get; set; }
    public decimal Spent { get; set; }
    public decimal Available { get; set; }
    public decimal LeftoverIn { get; set; }
}

public class AssignEnvelopeRequest
{
    public string Month { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class MoveEnvelopeRequest
{
    public string Month { get; set; } = string.Empty;
    public string FromCategoryId { get; set; } = string.Empty;
    public string ToCategoryId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

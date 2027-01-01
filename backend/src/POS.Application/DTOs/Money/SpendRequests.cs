namespace POS.Application.DTOs.Money;

public class CreateManualExpenseRequest
{
    public string? Date { get; set; }
    public string Merchant { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "EUR";
    public string? CategoryId { get; set; }
    public string? Note { get; set; }
}

public class UpdateSpendRequest
{
    public string? Date { get; set; }
    public string? Merchant { get; set; }
    public decimal? Amount { get; set; }
    public string? Currency { get; set; }
    public string? CategoryId { get; set; }
    public string? Note { get; set; }
    public bool ApplyToMerchant { get; set; }
}

public class CategoriseSpendRequest
{
    public string CategoryId { get; set; } = string.Empty;
    public bool ApplyToMerchant { get; set; } = true;
}

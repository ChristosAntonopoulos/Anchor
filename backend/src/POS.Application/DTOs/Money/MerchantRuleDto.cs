using POS.Application.DTOs;

namespace POS.Application.DTOs.Money;

public class MerchantRuleDto : ResponseDto
{
    public string Pattern { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
}

public class CreateMerchantRuleRequest
{
    public string Pattern { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
}

public class UpdateMerchantRuleRequest
{
    public string? Pattern { get; set; }
    public string? CategoryId { get; set; }
}

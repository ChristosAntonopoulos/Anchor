using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;
using POS.Application.DTOs.Money;
using POS.Application.Services.Money;
using POS.Shared.Results;

namespace POS.Api.Controllers;

/// <summary>
/// Money endpoints
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Tags("Money")]
public class MoneyController : BaseController
{
    private readonly MoneyService _moneyService;
    private readonly MoneyLedgerService _ledger;

    public MoneyController(MoneyService moneyService, MoneyLedgerService ledger)
    {
        _moneyService = moneyService;
        _ledger = ledger;
    }

    /// <summary>
    /// Get money summary for current month
    /// </summary>
    [HttpGet("summary")]
    [SwaggerOperation(OperationId = "Money_GetSummary", Summary = "Get money summary for current month")]
    [ProducesResponseType(typeof(ApiResponse<MoneySummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetMoneySummary()
    {
        var userId = GetUserId();
        var summary = await _moneyService.GetMoneySummaryAsync(userId);
        return Success(summary);
    }

    /// <summary>
    /// Create a new income entry
    /// </summary>
    /// <param name="request">Income entry request. Date, Source, and Amount are required.</param>
    /// <returns>Created income entry with generated ID</returns>
    /// <remarks>
    /// Example request:
    /// <code>
    /// {
    ///   "date": "2024-02-26",
    ///   "source": "Freelance Project",
    ///   "amount": 1500.00,
    ///   "currency": "EUR"
    /// }
    /// </code>
    /// Date format: YYYY-MM-DD
    /// Currency defaults to EUR if not provided.
    /// </remarks>
    /// <response code="200">Income entry created successfully</response>
    /// <response code="400">Validation error - missing required fields or invalid data</response>
    [HttpPost("income")]
    [SwaggerOperation(OperationId = "Money_CreateIncome", Summary = "Create a new income entry")]
    [ProducesResponseType(typeof(ApiResponse<IncomeEntryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreateIncome([FromBody] CreateIncomeRequest request)
    {
        var userId = GetUserId();
        var income = await _moneyService.CreateIncomeAsync(request, userId);
        return Success(income);
    }

    /// <summary>
    /// Get all income entries
    /// </summary>
    [HttpGet("income")]
    [SwaggerOperation(OperationId = "Money_GetAllIncome", Summary = "Get all income entries")]
    [ProducesResponseType(typeof(ApiResponse<List<IncomeEntryDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetAllIncome()
    {
        var userId = GetUserId();
        var income = await _moneyService.GetAllIncomeAsync(userId);
        return Success(income);
    }

    /// <summary>
    /// Get income entry by ID
    /// </summary>
    [HttpGet("income/{id}")]
    [ProducesResponseType(typeof(ApiResponse<IncomeEntryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetIncomeById(string id)
    {
        var userId = GetUserId();
        var income = await _moneyService.GetIncomeByIdAsync(id, userId);
        if (income == null)
        {
            return NotFound("Income entry not found");
        }
        return Success(income);
    }

    /// <summary>
    /// Update income entry
    /// </summary>
    [HttpPut("income/{id}")]
    [ProducesResponseType(typeof(ApiResponse<IncomeEntryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateIncome(string id, [FromBody] UpdateIncomeRequest request)
    {
        var userId = GetUserId();
        var income = await _moneyService.UpdateIncomeAsync(id, request, userId);
        if (income == null)
        {
            return NotFound("Income entry not found");
        }
        return Success(income);
    }

    /// <summary>
    /// Delete income entry
    /// </summary>
    [HttpDelete("income/{id}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> DeleteIncome(string id)
    {
        var userId = GetUserId();
        var deleted = await _moneyService.DeleteIncomeAsync(id, userId);
        if (!deleted)
        {
            return NotFound("Income entry not found");
        }
        return Success("Income entry deleted successfully");
    }

    [HttpPost("spend")]
    [SwaggerOperation(OperationId = "Money_CreateWalletSpend", Summary = "Record a Google Wallet payment")]
    [ProducesResponseType(typeof(ApiResponse<WalletSpendDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateWalletSpend([FromBody] CreateWalletSpendRequest request)
    {
        var userId = GetUserId();
        var spend = await _moneyService.CreateWalletSpendAsync(request, userId);
        return Success(spend);
    }

    [HttpGet("categories")]
    [SwaggerOperation(OperationId = "Money_ListCategories", Summary = "List money categories")]
    [ProducesResponseType(typeof(ApiResponse<List<MoneyCategoryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListCategories([FromQuery] bool includeArchived = false)
    {
        var items = await _ledger.ListCategoriesAsync(GetUserId(), includeArchived);
        return Success(items);
    }

    [HttpGet("categories/{id}")]
    [ProducesResponseType(typeof(ApiResponse<MoneyCategoryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCategory(string id)
    {
        var item = await _ledger.GetCategoryAsync(id, GetUserId());
        return item == null ? NotFound("Category not found") : Success(item);
    }

    [HttpPost("categories")]
    [ProducesResponseType(typeof(ApiResponse<MoneyCategoryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateCategory([FromBody] CreateMoneyCategoryRequest request)
    {
        var item = await _ledger.CreateCategoryAsync(request, GetUserId());
        return Success(item);
    }

    [HttpPut("categories/{id}")]
    [ProducesResponseType(typeof(ApiResponse<MoneyCategoryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCategory(string id, [FromBody] UpdateMoneyCategoryRequest request)
    {
        var item = await _ledger.UpdateCategoryAsync(id, request, GetUserId());
        return item == null ? NotFound("Category not found") : Success(item);
    }

    [HttpDelete("categories/{id}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCategory(string id)
    {
        var archived = await _ledger.ArchiveCategoryAsync(id, GetUserId());
        return archived ? Success("Category archived") : NotFound("Category not found");
    }

    [HttpGet("rules")]
    [SwaggerOperation(OperationId = "Money_ListRules", Summary = "List merchant rules")]
    [ProducesResponseType(typeof(ApiResponse<List<MerchantRuleDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListRules()
    {
        var items = await _ledger.ListRulesAsync(GetUserId());
        return Success(items);
    }

    [HttpGet("rules/{id}")]
    [ProducesResponseType(typeof(ApiResponse<MerchantRuleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRule(string id)
    {
        var item = await _ledger.GetRuleAsync(id, GetUserId());
        return item == null ? NotFound("Rule not found") : Success(item);
    }

    [HttpPost("rules")]
    [ProducesResponseType(typeof(ApiResponse<MerchantRuleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateRule([FromBody] CreateMerchantRuleRequest request)
    {
        var item = await _ledger.CreateRuleAsync(request, GetUserId());
        return Success(item);
    }

    [HttpPut("rules/{id}")]
    [ProducesResponseType(typeof(ApiResponse<MerchantRuleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRule(string id, [FromBody] UpdateMerchantRuleRequest request)
    {
        var item = await _ledger.UpdateRuleAsync(id, request, GetUserId());
        return item == null ? NotFound("Rule not found") : Success(item);
    }

    [HttpDelete("rules/{id}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRule(string id)
    {
        var deleted = await _ledger.DeleteRuleAsync(id, GetUserId());
        return deleted ? Success("Rule deleted") : NotFound("Rule not found");
    }

    [HttpGet("spends")]
    [SwaggerOperation(OperationId = "Money_ListSpends", Summary = "List spends")]
    [ProducesResponseType(typeof(ApiResponse<List<WalletSpendDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListSpends([FromQuery] string? month = null, [FromQuery] bool uncategorised = false)
    {
        var items = await _ledger.ListSpendsAsync(GetUserId(), month, uncategorised);
        return Success(items);
    }

    [HttpGet("spends/{id}")]
    [ProducesResponseType(typeof(ApiResponse<WalletSpendDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSpend(string id)
    {
        var item = await _ledger.GetSpendAsync(id, GetUserId());
        return item == null ? NotFound("Spend not found") : Success(item);
    }

    [HttpPost("expense")]
    [SwaggerOperation(OperationId = "Money_CreateManualExpense", Summary = "Create a manual expense")]
    [ProducesResponseType(typeof(ApiResponse<WalletSpendDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateManualExpense([FromBody] CreateManualExpenseRequest request)
    {
        var item = await _ledger.CreateManualExpenseAsync(request, GetUserId());
        return Success(item);
    }

    [HttpPut("spends/{id}")]
    [ProducesResponseType(typeof(ApiResponse<WalletSpendDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateSpend(string id, [FromBody] UpdateSpendRequest request)
    {
        var item = await _ledger.UpdateSpendAsync(id, request, GetUserId());
        return item == null ? NotFound("Spend not found") : Success(item);
    }

    [HttpPost("spends/{id}/categorise")]
    [ProducesResponseType(typeof(ApiResponse<WalletSpendDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CategoriseSpend(string id, [FromBody] CategoriseSpendRequest request)
    {
        var item = await _ledger.CategoriseSpendAsync(id, request, GetUserId());
        return item == null ? NotFound("Spend not found") : Success(item);
    }

    [HttpDelete("spends/{id}")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSpend(string id)
    {
        var deleted = await _ledger.DeleteSpendAsync(id, GetUserId());
        return deleted ? Success("Spend deleted") : NotFound("Spend not found");
    }

    [HttpGet("envelopes")]
    [SwaggerOperation(OperationId = "Money_GetEnvelopes", Summary = "Get envelope budget for a month")]
    [ProducesResponseType(typeof(ApiResponse<EnvelopeMonthDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEnvelopes([FromQuery] string? month = null)
    {
        var item = await _ledger.GetEnvelopesAsync(GetUserId(), month);
        return Success(item);
    }

    [HttpPost("envelopes/assign")]
    [SwaggerOperation(OperationId = "Money_AssignEnvelope", Summary = "Set assigned amount for a category this month")]
    [ProducesResponseType(typeof(ApiResponse<EnvelopeMonthDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AssignEnvelope([FromBody] AssignEnvelopeRequest request)
    {
        var item = await _ledger.AssignAsync(request, GetUserId());
        return Success(item);
    }

    [HttpPost("envelopes/move")]
    [SwaggerOperation(OperationId = "Money_MoveEnvelope", Summary = "Move money between envelopes")]
    [ProducesResponseType(typeof(ApiResponse<EnvelopeMonthDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> MoveEnvelope([FromBody] MoveEnvelopeRequest request)
    {
        var item = await _ledger.MoveAsync(request, GetUserId());
        return Success(item);
    }
}

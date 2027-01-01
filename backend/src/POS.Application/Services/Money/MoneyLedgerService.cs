using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using POS.Application.DTOs.Money;
using POS.Core.Entities.Money;
using POS.Core.Exceptions;
using POS.Infrastructure.Data;

namespace POS.Application.Services.Money;

/// <summary>
/// Categories, merchant rules, spends, and zero-based envelopes.
/// </summary>
public class MoneyLedgerService
{
    private static readonly HashSet<string> AllowedGroups = ["need", "want", "savings"];

    private readonly MongoDbContext _context;
    private readonly MoneyService _moneyService;
    private readonly ILogger<MoneyLedgerService> _logger;

    public MoneyLedgerService(MongoDbContext context, MoneyService moneyService, ILogger<MoneyLedgerService> logger)
    {
        _context = context;
        _moneyService = moneyService;
        _logger = logger;
    }

    public async Task EnsureReadyAsync(string userId)
    {
        await EnsureDefaultCategoriesAsync(userId);
        await _moneyService.SyncWalletSpendsAsync(userId);
        await ApplyRulesToUncategorisedAsync(userId);
    }

    public async Task<List<MoneyCategoryDto>> ListCategoriesAsync(string userId, bool includeArchived = false)
    {
        await EnsureDefaultCategoriesAsync(userId);
        var filter = Builders<MoneyCategory>.Filter.Eq(c => c.UserId, userId);
        if (!includeArchived)
        {
            filter &= Builders<MoneyCategory>.Filter.Eq(c => c.Archived, false);
        }

        var items = await _context.MoneyCategories.Find(filter).SortBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync();
        return items.Select(MapCategory).ToList();
    }

    public async Task<MoneyCategoryDto?> GetCategoryAsync(string id, string userId)
    {
        var item = await FindCategoryAsync(id, userId);
        return item == null ? null : MapCategory(item);
    }

    public async Task<MoneyCategoryDto> CreateCategoryAsync(CreateMoneyCategoryRequest request, string userId)
    {
        await EnsureDefaultCategoriesAsync(userId);
        var group = NormalizeGroup(request.Group);
        var sortOrder = request.SortOrder ?? await NextSortOrderAsync(userId);
        var category = new MoneyCategory
        {
            UserId = userId,
            Name = request.Name.Trim(),
            Icon = string.IsNullOrWhiteSpace(request.Icon) ? "pricetag" : request.Icon.Trim(),
            Color = string.IsNullOrWhiteSpace(request.Color) ? "#A4CDBB" : request.Color.Trim(),
            Group = group,
            SortOrder = sortOrder,
            Archived = false
        };
        await _context.MoneyCategories.InsertOneAsync(category);
        return MapCategory(category);
    }

    public async Task<MoneyCategoryDto?> UpdateCategoryAsync(string id, UpdateMoneyCategoryRequest request, string userId)
    {
        var existing = await FindCategoryAsync(id, userId);
        if (existing == null)
        {
            return null;
        }

        var update = Builders<MoneyCategory>.Update.Set(c => c.UpdatedAt, DateTime.UtcNow);
        if (request.Name != null)
        {
            update = update.Set(c => c.Name, request.Name.Trim());
        }
        if (request.Icon != null)
        {
            update = update.Set(c => c.Icon, request.Icon.Trim());
        }
        if (request.Color != null)
        {
            update = update.Set(c => c.Color, request.Color.Trim());
        }
        if (request.Group != null)
        {
            update = update.Set(c => c.Group, NormalizeGroup(request.Group));
        }
        if (request.SortOrder.HasValue)
        {
            update = update.Set(c => c.SortOrder, request.SortOrder.Value);
        }
        if (request.Archived.HasValue)
        {
            update = update.Set(c => c.Archived, request.Archived.Value);
        }

        await _context.MoneyCategories.UpdateOneAsync(CategoryFilter(id, userId), update);
        var updated = await FindCategoryAsync(id, userId);
        return updated == null ? null : MapCategory(updated);
    }

    public async Task<bool> ArchiveCategoryAsync(string id, string userId)
    {
        var result = await _context.MoneyCategories.UpdateOneAsync(
            CategoryFilter(id, userId),
            Builders<MoneyCategory>.Update.Set(c => c.Archived, true).Set(c => c.UpdatedAt, DateTime.UtcNow));
        return result.MatchedCount > 0;
    }

    public async Task<List<MerchantRuleDto>> ListRulesAsync(string userId)
    {
        var rules = await _context.MerchantRules
            .Find(r => r.UserId == userId)
            .SortBy(r => r.Pattern)
            .ToListAsync();
        var categories = await LoadCategoryMapAsync(userId);
        return rules.Select(rule => MapRule(rule, categories)).ToList();
    }

    public async Task<MerchantRuleDto?> GetRuleAsync(string id, string userId)
    {
        var rule = await FindRuleAsync(id, userId);
        if (rule == null)
        {
            return null;
        }

        var categories = await LoadCategoryMapAsync(userId);
        return MapRule(rule, categories);
    }

    public async Task<MerchantRuleDto> CreateRuleAsync(CreateMerchantRuleRequest request, string userId)
    {
        var category = await RequireActiveCategoryAsync(request.CategoryId, userId);
        var pattern = RequirePattern(request.Pattern);
        var existing = await FindRuleByPatternAsync(userId, pattern);
        if (existing != null)
        {
            existing.CategoryId = category.Id;
            existing.UpdatedAt = DateTime.UtcNow;
            await _context.MerchantRules.ReplaceOneAsync(RuleFilter(existing.Id, userId), existing);
            await RecategoriseMerchantAsync(userId, pattern, category.Id);
            return MapRule(existing, new Dictionary<string, MoneyCategory> { [category.Id] = category });
        }

        var rule = new MerchantRule
        {
            UserId = userId,
            Pattern = pattern,
            CategoryId = category.Id
        };
        await _context.MerchantRules.InsertOneAsync(rule);
        await RecategoriseMerchantAsync(userId, pattern, category.Id);
        return MapRule(rule, new Dictionary<string, MoneyCategory> { [category.Id] = category });
    }

    public async Task<MerchantRuleDto?> UpdateRuleAsync(string id, UpdateMerchantRuleRequest request, string userId)
    {
        var existing = await FindRuleAsync(id, userId);
        if (existing == null)
        {
            return null;
        }

        if (request.Pattern != null)
        {
            existing.Pattern = RequirePattern(request.Pattern);
        }
        if (request.CategoryId != null)
        {
            var category = await RequireActiveCategoryAsync(request.CategoryId, userId);
            existing.CategoryId = category.Id;
        }

        existing.UpdatedAt = DateTime.UtcNow;
        await _context.MerchantRules.ReplaceOneAsync(RuleFilter(id, userId), existing);
        await RecategoriseMerchantAsync(userId, existing.Pattern, existing.CategoryId);
        var categories = await LoadCategoryMapAsync(userId);
        return MapRule(existing, categories);
    }

    public async Task<bool> DeleteRuleAsync(string id, string userId)
    {
        var result = await _context.MerchantRules.DeleteOneAsync(RuleFilter(id, userId));
        return result.DeletedCount > 0;
    }

    public async Task<List<WalletSpendDto>> ListSpendsAsync(string userId, string? month, bool uncategorisedOnly)
    {
        await EnsureReadyAsync(userId);
        var filter = Builders<WalletSpend>.Filter.Eq(s => s.UserId, userId);
        if (!string.IsNullOrWhiteSpace(month))
        {
            if (!MoneyDates.IsMonth(month))
            {
                throw new ValidationException("month", "Month must be YYYY-MM");
            }

            var (start, end) = MoneyDates.MonthRange(month);
            filter &= Builders<WalletSpend>.Filter.Gte(s => s.Date, start) & Builders<WalletSpend>.Filter.Lte(s => s.Date, end);
        }

        if (uncategorisedOnly)
        {
            filter &= UncategorisedFilter();
        }

        var spends = await _context.WalletSpends.Find(filter).SortByDescending(s => s.Date).ThenByDescending(s => s.CreatedAt).ToListAsync();
        return spends.Select(MapSpend).ToList();
    }

    public async Task<WalletSpendDto?> GetSpendAsync(string id, string userId)
    {
        var spend = await FindSpendAsync(id, userId);
        return spend == null ? null : MapSpend(spend);
    }

    public async Task<WalletSpendDto> CreateManualExpenseAsync(CreateManualExpenseRequest request, string userId)
    {
        await EnsureDefaultCategoriesAsync(userId);
        var date = string.IsNullOrWhiteSpace(request.Date) ? MoneyDates.AthensTodayString() : request.Date;
        if (!MoneyDates.IsDay(date))
        {
            throw new ValidationException("date", "Date must be YYYY-MM-DD");
        }

        string? categoryId = request.CategoryId;
        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            await RequireActiveCategoryAsync(categoryId, userId);
        }
        else
        {
            categoryId = await MatchRuleCategoryIdAsync(userId, request.Merchant);
        }

        var spend = new WalletSpend
        {
            UserId = userId,
            Date = MoneyDates.ParseDay(date),
            Merchant = request.Merchant.Trim(),
            Amount = request.Amount,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "EUR" : request.Currency.ToUpperInvariant(),
            SourceNotificationId = $"manual:{Guid.NewGuid():N}",
            PackageName = string.Empty,
            CategoryId = categoryId,
            Source = "manual",
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()
        };

        await _context.WalletSpends.InsertOneAsync(spend);

        if (!string.IsNullOrWhiteSpace(request.CategoryId))
        {
            await UpsertRuleAndApplyAsync(userId, spend.Merchant, request.CategoryId, applyToExisting: true);
        }

        return MapSpend(spend);
    }

    public async Task<WalletSpendDto?> UpdateSpendAsync(string id, UpdateSpendRequest request, string userId)
    {
        var existing = await FindSpendAsync(id, userId);
        if (existing == null)
        {
            return null;
        }

        if (request.Date != null)
        {
            if (!MoneyDates.IsDay(request.Date))
            {
                throw new ValidationException("date", "Date must be YYYY-MM-DD");
            }
            existing.Date = MoneyDates.ParseDay(request.Date);
        }
        if (request.Merchant != null)
        {
            existing.Merchant = request.Merchant.Trim();
        }
        if (request.Amount.HasValue)
        {
            existing.Amount = request.Amount.Value;
        }
        if (request.Currency != null)
        {
            existing.Currency = request.Currency.ToUpperInvariant();
        }
        if (request.Note != null)
        {
            existing.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        }
        if (request.CategoryId != null)
        {
            if (request.CategoryId.Length == 0)
            {
                existing.CategoryId = null;
            }
            else
            {
                await RequireActiveCategoryAsync(request.CategoryId, userId);
                existing.CategoryId = request.CategoryId;
            }
        }

        existing.UpdatedAt = DateTime.UtcNow;
        await _context.WalletSpends.ReplaceOneAsync(SpendFilter(id, userId), existing);

        if (request.CategoryId != null && request.ApplyToMerchant && !string.IsNullOrWhiteSpace(existing.CategoryId))
        {
            await UpsertRuleAndApplyAsync(userId, existing.Merchant, existing.CategoryId, applyToExisting: true);
            existing = await FindSpendAsync(id, userId) ?? existing;
        }
        else if (request.Merchant != null && string.IsNullOrWhiteSpace(existing.CategoryId))
        {
            var matched = await MatchRuleCategoryIdAsync(userId, existing.Merchant);
            if (matched != null)
            {
                existing.CategoryId = matched;
                existing.UpdatedAt = DateTime.UtcNow;
                await _context.WalletSpends.ReplaceOneAsync(SpendFilter(id, userId), existing);
            }
        }

        return MapSpend(existing);
    }

    public async Task<WalletSpendDto?> CategoriseSpendAsync(string id, CategoriseSpendRequest request, string userId)
    {
        var existing = await FindSpendAsync(id, userId);
        if (existing == null)
        {
            return null;
        }

        var category = await RequireActiveCategoryAsync(request.CategoryId, userId);
        existing.CategoryId = category.Id;
        existing.UpdatedAt = DateTime.UtcNow;
        await _context.WalletSpends.ReplaceOneAsync(SpendFilter(id, userId), existing);

        if (request.ApplyToMerchant)
        {
            await UpsertRuleAndApplyAsync(userId, existing.Merchant, category.Id, applyToExisting: true);
            existing = await FindSpendAsync(id, userId) ?? existing;
        }

        return MapSpend(existing);
    }

    public async Task<bool> DeleteSpendAsync(string id, string userId)
    {
        var result = await _context.WalletSpends.DeleteOneAsync(SpendFilter(id, userId));
        return result.DeletedCount > 0;
    }

    public async Task<EnvelopeMonthDto> GetEnvelopesAsync(string userId, string? month)
    {
        await EnsureReadyAsync(userId);
        var targetMonth = string.IsNullOrWhiteSpace(month) ? MoneyDates.CurrentMonth() : month;
        if (!MoneyDates.IsMonth(targetMonth))
        {
            throw new ValidationException("month", "Month must be YYYY-MM");
        }

        var categories = await _context.MoneyCategories
            .Find(c => c.UserId == userId)
            .SortBy(c => c.SortOrder)
            .ToListAsync();
        var categoryIds = categories.Select(c => c.Id).ToList();

        var income = await _context.IncomeEntries.Find(i => i.UserId == userId).ToListAsync();
        var spends = await _context.WalletSpends.Find(s => s.UserId == userId).ToListAsync();
        var assignments = await _context.EnvelopeAssignments.Find(a => a.UserId == userId).ToListAsync();

        var firstMonth = FirstActivityMonth(income, spends, assignments, targetMonth);
        var months = EnvelopeCalculator.MonthsInclusive(firstMonth, targetMonth);
        var inputs = months.Select(m => BuildMonthInputs(m, categoryIds, income, spends, assignments)).ToList();
        var computed = EnvelopeCalculator.Compute(categoryIds, inputs, targetMonth);

        var (start, end) = MoneyDates.MonthRange(targetMonth);
        var monthSpends = spends.Where(s => s.Date >= start && s.Date <= end).OrderByDescending(s => s.Date).ThenByDescending(s => s.CreatedAt).ToList();
        var uncategorised = spends
            .Where(s => string.IsNullOrWhiteSpace(s.CategoryId))
            .OrderByDescending(s => s.Date)
            .ThenByDescending(s => s.CreatedAt)
            .ToList();

        var categoryById = categories.ToDictionary(c => c.Id);
        var envelopes = computed.Categories
            .Select(row =>
            {
                categoryById.TryGetValue(row.CategoryId, out var category);
                return new EnvelopeCategoryDto
                {
                    CategoryId = row.CategoryId,
                    Name = category?.Name ?? "Unknown",
                    Icon = category?.Icon ?? "pricetag",
                    Color = category?.Color ?? "#A4CDBB",
                    Group = category?.Group ?? "want",
                    SortOrder = category?.SortOrder ?? 0,
                    Archived = category?.Archived ?? false,
                    Assigned = row.Assigned,
                    Spent = row.Spent,
                    Available = row.Available,
                    LeftoverIn = row.LeftoverIn
                };
            })
            .Where(row => !row.Archived || row.Assigned != 0 || row.Spent != 0 || row.Available != 0 || row.LeftoverIn != 0)
            .ToList();

        var recent = monthSpends
            .Where(s => !string.IsNullOrWhiteSpace(s.CategoryId))
            .Select(s => s.CategoryId!)
            .Distinct()
            .Take(8)
            .ToList();
        var mostUsed = spends
            .Where(s => !string.IsNullOrWhiteSpace(s.CategoryId))
            .GroupBy(s => s.CategoryId!)
            .OrderByDescending(g => g.Count())
            .Select(g => g.Key)
            .Take(8)
            .ToList();

        return new EnvelopeMonthDto
        {
            Month = targetMonth,
            ToAssign = computed.ToAssign,
            TotalSpent = monthSpends.Sum(s => s.Amount),
            TotalIncome = computed.TotalIncome,
            Envelopes = envelopes,
            Uncategorised = uncategorised.Select(MapSpend).ToList(),
            Spends = monthSpends.Select(MapSpend).ToList(),
            Categories = categories.Where(c => !c.Archived).Select(MapCategory).ToList(),
            RecentCategoryIds = recent,
            MostUsedCategoryIds = mostUsed
        };
    }

    public async Task<EnvelopeMonthDto> AssignAsync(AssignEnvelopeRequest request, string userId)
    {
        await EnsureReadyAsync(userId);
        if (!MoneyDates.IsMonth(request.Month))
        {
            throw new ValidationException("month", "Month must be YYYY-MM");
        }

        await RequireCategoryAsync(request.CategoryId, userId);
        await SetAssignedAsync(userId, request.Month, request.CategoryId, request.Amount);
        return await GetEnvelopesAsync(userId, request.Month);
    }

    public async Task<EnvelopeMonthDto> MoveAsync(MoveEnvelopeRequest request, string userId)
    {
        await EnsureReadyAsync(userId);
        if (!MoneyDates.IsMonth(request.Month))
        {
            throw new ValidationException("month", "Month must be YYYY-MM");
        }

        await RequireCategoryAsync(request.FromCategoryId, userId);
        await RequireCategoryAsync(request.ToCategoryId, userId);

        var from = await GetAssignedAsync(userId, request.Month, request.FromCategoryId);
        var to = await GetAssignedAsync(userId, request.Month, request.ToCategoryId);
        await SetAssignedAsync(userId, request.Month, request.FromCategoryId, from - request.Amount);
        await SetAssignedAsync(userId, request.Month, request.ToCategoryId, to + request.Amount);
        return await GetEnvelopesAsync(userId, request.Month);
    }

    public async Task<string?> MatchRuleCategoryIdAsync(string userId, string merchant)
    {
        var pattern = MerchantNormalizer.Normalize(merchant);
        if (pattern.Length == 0)
        {
            return null;
        }

        var rule = await FindRuleByPatternAsync(userId, pattern);
        return rule?.CategoryId;
    }

    private async Task EnsureDefaultCategoriesAsync(string userId)
    {
        var count = await _context.MoneyCategories.Find(c => c.UserId == userId).Limit(1).CountDocumentsAsync();
        if (count > 0)
        {
            return;
        }

        var docs = MoneyCategoryDefaults.All.Select(item => new MoneyCategory
        {
            UserId = userId,
            Name = item.Name,
            Icon = item.Icon,
            Color = item.Color,
            Group = item.Group,
            SortOrder = item.SortOrder,
            Archived = false
        }).ToList();

        if (docs.Count > 0)
        {
            await _context.MoneyCategories.InsertManyAsync(docs);
            _logger.LogInformation("Seeded {Count} default money categories for user {UserId}", docs.Count, userId);
        }
    }

    private async Task ApplyRulesToUncategorisedAsync(string userId)
    {
        var rules = await _context.MerchantRules.Find(r => r.UserId == userId).ToListAsync();
        if (rules.Count == 0)
        {
            return;
        }

        var byPattern = rules.ToDictionary(r => r.Pattern, r => r.CategoryId);
        var uncategorised = await _context.WalletSpends.Find(
            Builders<WalletSpend>.Filter.Eq(s => s.UserId, userId) & UncategorisedFilter()).ToListAsync();

        foreach (var spend in uncategorised)
        {
            var pattern = MerchantNormalizer.Normalize(spend.Merchant);
            if (byPattern.TryGetValue(pattern, out var categoryId))
            {
                await _context.WalletSpends.UpdateOneAsync(
                    SpendFilter(spend.Id, userId),
                    Builders<WalletSpend>.Update.Set(s => s.CategoryId, categoryId).Set(s => s.UpdatedAt, DateTime.UtcNow));
            }
        }
    }

    private async Task UpsertRuleAndApplyAsync(string userId, string merchant, string categoryId, bool applyToExisting)
    {
        var pattern = RequirePattern(merchant);
        var existing = await FindRuleByPatternAsync(userId, pattern);
        if (existing == null)
        {
            await _context.MerchantRules.InsertOneAsync(new MerchantRule
            {
                UserId = userId,
                Pattern = pattern,
                CategoryId = categoryId
            });
        }
        else if (existing.CategoryId != categoryId)
        {
            existing.CategoryId = categoryId;
            existing.UpdatedAt = DateTime.UtcNow;
            await _context.MerchantRules.ReplaceOneAsync(RuleFilter(existing.Id, userId), existing);
        }

        if (applyToExisting)
        {
            await RecategoriseMerchantAsync(userId, pattern, categoryId);
        }
    }

    private async Task RecategoriseMerchantAsync(string userId, string pattern, string categoryId)
    {
        var spends = await _context.WalletSpends.Find(s => s.UserId == userId).ToListAsync();
        foreach (var spend in spends)
        {
            if (!MerchantNormalizer.Matches(spend.Merchant, pattern))
            {
                continue;
            }

            if (spend.CategoryId == categoryId)
            {
                continue;
            }

            await _context.WalletSpends.UpdateOneAsync(
                SpendFilter(spend.Id, userId),
                Builders<WalletSpend>.Update.Set(s => s.CategoryId, categoryId).Set(s => s.UpdatedAt, DateTime.UtcNow));
        }
    }

    private EnvelopeCalculator.MonthInputs BuildMonthInputs(
        string month,
        IReadOnlyList<string> categoryIds,
        List<IncomeEntry> income,
        List<WalletSpend> spends,
        List<EnvelopeAssignment> assignments)
    {
        var (start, end) = MoneyDates.MonthRange(month);
        var assigned = categoryIds.ToDictionary(id => id, _ => 0m);
        foreach (var row in assignments.Where(a => a.Month == month))
        {
            if (assigned.ContainsKey(row.CategoryId))
            {
                assigned[row.CategoryId] = row.Assigned;
            }
        }

        var spent = categoryIds.ToDictionary(id => id, _ => 0m);
        foreach (var spend in spends.Where(s => s.Date >= start && s.Date <= end && !string.IsNullOrWhiteSpace(s.CategoryId)))
        {
            if (spent.ContainsKey(spend.CategoryId!))
            {
                spent[spend.CategoryId!] += spend.Amount;
            }
        }

        var monthIncome = income.Where(i => i.Date >= start && i.Date <= end).Sum(i => i.Amount);
        return new EnvelopeCalculator.MonthInputs(month, monthIncome, assigned, spent);
    }

    private static string FirstActivityMonth(
        List<IncomeEntry> income,
        List<WalletSpend> spends,
        List<EnvelopeAssignment> assignments,
        string targetMonth)
    {
        var months = new List<string> { targetMonth };
        months.AddRange(income.Select(i => i.Date.ToString("yyyy-MM")));
        months.AddRange(spends.Select(s => s.Date.ToString("yyyy-MM")));
        months.AddRange(assignments.Select(a => a.Month).Where(MoneyDates.IsMonth));
        return months.Min()!;
    }

    private async Task SetAssignedAsync(string userId, string month, string categoryId, decimal amount)
    {
        var filter = Builders<EnvelopeAssignment>.Filter.And(
            Builders<EnvelopeAssignment>.Filter.Eq(a => a.UserId, userId),
            Builders<EnvelopeAssignment>.Filter.Eq(a => a.Month, month),
            Builders<EnvelopeAssignment>.Filter.Eq(a => a.CategoryId, categoryId));
        var existing = await _context.EnvelopeAssignments.Find(filter).FirstOrDefaultAsync();
        if (existing == null)
        {
            await _context.EnvelopeAssignments.InsertOneAsync(new EnvelopeAssignment
            {
                UserId = userId,
                Month = month,
                CategoryId = categoryId,
                Assigned = amount
            });
            return;
        }

        existing.Assigned = amount;
        existing.UpdatedAt = DateTime.UtcNow;
        await _context.EnvelopeAssignments.ReplaceOneAsync(filter, existing);
    }

    private async Task<decimal> GetAssignedAsync(string userId, string month, string categoryId)
    {
        var existing = await _context.EnvelopeAssignments.Find(a =>
            a.UserId == userId && a.Month == month && a.CategoryId == categoryId).FirstOrDefaultAsync();
        return existing?.Assigned ?? 0m;
    }

    private async Task<int> NextSortOrderAsync(string userId)
    {
        var last = await _context.MoneyCategories.Find(c => c.UserId == userId).SortByDescending(c => c.SortOrder).FirstOrDefaultAsync();
        return (last?.SortOrder ?? 0) + 10;
    }

    private async Task<MoneyCategory> RequireActiveCategoryAsync(string id, string userId)
    {
        var category = await RequireCategoryAsync(id, userId);
        if (category.Archived)
        {
            throw new ValidationException("categoryId", "Category is archived");
        }
        return category;
    }

    private async Task<MoneyCategory> RequireCategoryAsync(string id, string userId)
    {
        var category = await FindCategoryAsync(id, userId);
        if (category == null)
        {
            throw new ValidationException("categoryId", "Category not found");
        }
        return category;
    }

    private static string RequirePattern(string merchant)
    {
        var pattern = MerchantNormalizer.Normalize(merchant);
        if (pattern.Length == 0)
        {
            throw new ValidationException("pattern", "Merchant pattern is required");
        }
        return pattern;
    }

    private static string NormalizeGroup(string? group)
    {
        var value = (group ?? "want").Trim().ToLowerInvariant();
        if (!AllowedGroups.Contains(value))
        {
            throw new ValidationException("group", "Group must be need, want, or savings");
        }
        return value;
    }

    private async Task<Dictionary<string, MoneyCategory>> LoadCategoryMapAsync(string userId)
    {
        var categories = await _context.MoneyCategories.Find(c => c.UserId == userId).ToListAsync();
        return categories.ToDictionary(c => c.Id);
    }

    private Task<MoneyCategory?> FindCategoryAsync(string id, string userId) =>
        _context.MoneyCategories.Find(CategoryFilter(id, userId)).FirstOrDefaultAsync()!;

    private Task<MerchantRule?> FindRuleAsync(string id, string userId) =>
        _context.MerchantRules.Find(RuleFilter(id, userId)).FirstOrDefaultAsync()!;

    private Task<MerchantRule?> FindRuleByPatternAsync(string userId, string pattern) =>
        _context.MerchantRules.Find(r => r.UserId == userId && r.Pattern == pattern).FirstOrDefaultAsync()!;

    private Task<WalletSpend?> FindSpendAsync(string id, string userId) =>
        _context.WalletSpends.Find(SpendFilter(id, userId)).FirstOrDefaultAsync()!;

    private static FilterDefinition<MoneyCategory> CategoryFilter(string id, string userId) =>
        Builders<MoneyCategory>.Filter.And(
            Builders<MoneyCategory>.Filter.Eq(c => c.Id, id),
            Builders<MoneyCategory>.Filter.Eq(c => c.UserId, userId));

    private static FilterDefinition<MerchantRule> RuleFilter(string id, string userId) =>
        Builders<MerchantRule>.Filter.And(
            Builders<MerchantRule>.Filter.Eq(r => r.Id, id),
            Builders<MerchantRule>.Filter.Eq(r => r.UserId, userId));

    private static FilterDefinition<WalletSpend> SpendFilter(string id, string userId) =>
        Builders<WalletSpend>.Filter.And(
            Builders<WalletSpend>.Filter.Eq(s => s.Id, id),
            Builders<WalletSpend>.Filter.Eq(s => s.UserId, userId));

    private static FilterDefinition<WalletSpend> UncategorisedFilter() =>
        Builders<WalletSpend>.Filter.Or(
            Builders<WalletSpend>.Filter.Eq(s => s.CategoryId, null),
            Builders<WalletSpend>.Filter.Eq(s => s.CategoryId, string.Empty),
            Builders<WalletSpend>.Filter.Exists(s => s.CategoryId, false));

    private static MoneyCategoryDto MapCategory(MoneyCategory category) => new()
    {
        Id = category.Id,
        CreatedAt = category.CreatedAt,
        UpdatedAt = category.UpdatedAt,
        Name = category.Name,
        Icon = category.Icon,
        Color = category.Color,
        Group = category.Group,
        SortOrder = category.SortOrder,
        Archived = category.Archived
    };

    private static MerchantRuleDto MapRule(MerchantRule rule, IReadOnlyDictionary<string, MoneyCategory> categories) => new()
    {
        Id = rule.Id,
        CreatedAt = rule.CreatedAt,
        UpdatedAt = rule.UpdatedAt,
        Pattern = rule.Pattern,
        CategoryId = rule.CategoryId,
        CategoryName = categories.TryGetValue(rule.CategoryId, out var category) ? category.Name : null
    };

    internal static WalletSpendDto MapSpend(WalletSpend spend) => new()
    {
        Id = spend.Id,
        CreatedAt = spend.CreatedAt,
        UpdatedAt = spend.UpdatedAt,
        Date = spend.Date.ToString("yyyy-MM-dd"),
        Merchant = spend.Merchant,
        Amount = spend.Amount,
        Currency = spend.Currency,
        SourceNotificationId = spend.SourceNotificationId,
        PackageName = spend.PackageName,
        CategoryId = string.IsNullOrWhiteSpace(spend.CategoryId) ? null : spend.CategoryId,
        Source = string.IsNullOrWhiteSpace(spend.Source) ? "wallet" : spend.Source,
        Note = spend.Note
    };
}

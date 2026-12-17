using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using POS.Application.DTOs.Prep;
using POS.Core.Entities.Prep;
using POS.Core.Exceptions;
using POS.Infrastructure.Data;

namespace POS.Application.Services.Prep;

public class PrepItemService
{
    private static readonly string[] SeedTitles =
    [
        "Coffee ready in the machine",
        "Clothes laid out",
        "Water bottle filled",
        "Gym bag packed",
    ];

    private readonly MongoDbContext _context;
    private readonly ILogger<PrepItemService> _logger;

    public PrepItemService(MongoDbContext context, ILogger<PrepItemService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<PrepListDto> ListAsync(string userId, string? localDate, CancellationToken ct = default)
    {
        await EnsureSeedAsync(userId, ct);
        var date = NormalizeDate(localDate);
        var items = await _context.PrepItems
            .Find(i => i.UserId == userId)
            .ToListAsync(ct);
        var day = await GetOrCreateDayAsync(userId, date, ct);
        var checkedIds = new HashSet<string>(day.CheckedItemIds, StringComparer.OrdinalIgnoreCase);

        var dtos = items
            .OrderBy(i => i.Order)
            .ThenBy(i => i.CreatedAt)
            .Select(i => ToDto(i, date, checkedIds.Contains(i.Id)))
            .ToList();

        var enabled = dtos.Where(d => d.Enabled).ToList();
        return new PrepListDto
        {
            LocalDate = date,
            Items = dtos,
            AllChecked = enabled.Count > 0 && enabled.All(d => d.Checked),
        };
    }

    public async Task<PrepItemDto> CreateAsync(string userId, CreatePrepItemRequest request, CancellationToken ct = default)
    {
        await EnsureSeedAsync(userId, ct);
        var title = (request.Title ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title))
            throw new ValidationException("title", "Title is required");

        var maxOrder = await _context.PrepItems
            .Find(i => i.UserId == userId)
            .Project(i => i.Order)
            .ToListAsync(ct);
        var order = request.Order ?? (maxOrder.Count == 0 ? 0 : maxOrder.Max() + 1);

        var item = new PrepItem
        {
            UserId = userId,
            Title = title,
            Order = order,
            Enabled = request.Enabled ?? true,
        };
        await _context.PrepItems.InsertOneAsync(item, cancellationToken: ct);
        _logger.LogInformation("Created prep item {Id} for user {UserId}", item.Id, userId);
        return ToDto(item, TodayLocal(), false);
    }

    public async Task<PrepItemDto> UpdateAsync(
        string userId,
        string id,
        UpdatePrepItemRequest request,
        string? localDate,
        CancellationToken ct = default)
    {
        var item = await _context.PrepItems
            .Find(i => i.Id == id && i.UserId == userId)
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("PrepItem", id);

        if (request.Title != null)
        {
            var title = request.Title.Trim();
            if (string.IsNullOrWhiteSpace(title))
                throw new ValidationException("title", "Title is required");
            item.Title = title;
        }

        if (request.Order.HasValue)
            item.Order = request.Order.Value;
        if (request.Enabled.HasValue)
            item.Enabled = request.Enabled.Value;

        item.UpdatedAt = DateTime.UtcNow;
        await _context.PrepItems.ReplaceOneAsync(i => i.Id == item.Id, item, cancellationToken: ct);

        var date = NormalizeDate(localDate);
        var checkedToday = false;
        if (request.Checked.HasValue)
        {
            checkedToday = await SetCheckedAsync(userId, item.Id, date, request.Checked.Value, ct);
        }
        else
        {
            var day = await GetOrCreateDayAsync(userId, date, ct);
            checkedToday = day.CheckedItemIds.Contains(item.Id, StringComparer.OrdinalIgnoreCase);
        }

        return ToDto(item, date, checkedToday);
    }

    public async Task<bool> DeleteAsync(string userId, string id, CancellationToken ct = default)
    {
        var result = await _context.PrepItems.DeleteOneAsync(
            i => i.Id == id && i.UserId == userId,
            cancellationToken: ct);
        if (result.DeletedCount == 0)
            return false;

        // Drop ticks for this item across days (best-effort).
        var filter = Builders<PrepDayState>.Filter.Eq(d => d.UserId, userId);
        var update = Builders<PrepDayState>.Update.Pull(d => d.CheckedItemIds, id);
        await _context.PrepDayStates.UpdateManyAsync(filter, update, cancellationToken: ct);
        return true;
    }

    public async Task<PrepListDto> ReorderAsync(string userId, ReorderPrepItemsRequest request, CancellationToken ct = default)
    {
        await EnsureSeedAsync(userId, ct);
        var items = await _context.PrepItems.Find(i => i.UserId == userId).ToListAsync(ct);
        var byId = items.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);
        var order = 0;
        foreach (var id in request.Ids)
        {
            if (!byId.TryGetValue(id, out var item))
                continue;
            item.Order = order++;
            item.UpdatedAt = DateTime.UtcNow;
            await _context.PrepItems.ReplaceOneAsync(i => i.Id == item.Id, item, cancellationToken: ct);
            byId.Remove(id);
        }

        foreach (var leftover in byId.Values.OrderBy(i => i.Order))
        {
            leftover.Order = order++;
            leftover.UpdatedAt = DateTime.UtcNow;
            await _context.PrepItems.ReplaceOneAsync(i => i.Id == leftover.Id, leftover, cancellationToken: ct);
        }

        return await ListAsync(userId, TodayLocal(), ct);
    }

    private async Task EnsureSeedAsync(string userId, CancellationToken ct)
    {
        var count = await _context.PrepItems.CountDocumentsAsync(
            i => i.UserId == userId,
            cancellationToken: ct);
        if (count > 0)
            return;

        var now = DateTime.UtcNow;
        var seeds = SeedTitles.Select((title, i) => new PrepItem
        {
            UserId = userId,
            Title = title,
            Order = i,
            Enabled = true,
            CreatedAt = now,
        }).ToList();
        await _context.PrepItems.InsertManyAsync(seeds, cancellationToken: ct);
        _logger.LogInformation("Seeded {Count} prep items for user {UserId}", seeds.Count, userId);
    }

    private async Task<PrepDayState> GetOrCreateDayAsync(string userId, string localDate, CancellationToken ct)
    {
        var existing = await _context.PrepDayStates
            .Find(d => d.UserId == userId && d.LocalDate == localDate)
            .FirstOrDefaultAsync(ct);
        if (existing != null)
            return existing;

        var created = new PrepDayState
        {
            UserId = userId,
            LocalDate = localDate,
            CheckedItemIds = new List<string>(),
        };
        await _context.PrepDayStates.InsertOneAsync(created, cancellationToken: ct);
        return created;
    }

    private async Task<bool> SetCheckedAsync(
        string userId,
        string itemId,
        string localDate,
        bool checkedValue,
        CancellationToken ct)
    {
        var day = await GetOrCreateDayAsync(userId, localDate, ct);
        var set = new HashSet<string>(day.CheckedItemIds, StringComparer.OrdinalIgnoreCase);
        if (checkedValue)
            set.Add(itemId);
        else
            set.Remove(itemId);
        day.CheckedItemIds = set.ToList();
        day.UpdatedAt = DateTime.UtcNow;
        await _context.PrepDayStates.ReplaceOneAsync(d => d.Id == day.Id, day, cancellationToken: ct);
        return checkedValue;
    }

    private static PrepItemDto ToDto(PrepItem item, string localDate, bool checkedValue) =>
        new()
        {
            Id = item.Id,
            Title = item.Title,
            Order = item.Order,
            Enabled = item.Enabled,
            Checked = checkedValue,
            LocalDate = localDate,
        };

    private static string NormalizeDate(string? localDate)
    {
        if (!string.IsNullOrWhiteSpace(localDate) &&
            DateTime.TryParseExact(localDate.Trim(), "yyyy-MM-dd", null,
                System.Globalization.DateTimeStyles.None, out _))
        {
            return localDate.Trim();
        }

        return TodayLocal();
    }

    /// <summary>Athens calendar date for Chris's device-local day boundary.</summary>
    private static string TodayLocal()
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("Europe/Athens");
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).ToString("yyyy-MM-dd");
        }
        catch
        {
            return DateTime.UtcNow.ToString("yyyy-MM-dd");
        }
    }
}

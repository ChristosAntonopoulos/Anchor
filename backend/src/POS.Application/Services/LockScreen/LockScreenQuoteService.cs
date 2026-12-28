using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using POS.Application.DTOs.LockScreen;
using POS.Core.Entities.LockScreen;
using POS.Core.Exceptions;
using POS.Infrastructure.Data;

namespace POS.Application.Services.LockScreen;

public class LockScreenQuoteService
{
    private readonly MongoDbContext _context;
    private readonly ILogger<LockScreenQuoteService> _logger;

    public LockScreenQuoteService(MongoDbContext context, ILogger<LockScreenQuoteService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<LockScreenQuoteCatalogDto> ListAsync(string userId, CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        await EnsureSeedAsync(uid, ct);
        var items = await _context.LockScreenQuotes
            .Find(q => q.UserId == uid)
            .SortBy(q => q.Order)
            .ThenBy(q => q.CreatedAt)
            .ToListAsync(ct);
        var settings = await GetOrCreateSettingsAsync(uid, ct);
        return new LockScreenQuoteCatalogDto
        {
            Items = items.Select(ToDto).ToList(),
            Count = items.Count,
            TimeoutSeconds = LockScreenQuoteRules.ClampTimeout(settings.TimeoutSeconds),
        };
    }

    public async Task<LockScreenQuoteDto?> GetByIdAsync(string id, string userId, CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        await EnsureSeedAsync(uid, ct);
        var quote = await FindOwnedAsync(id, uid, ct);
        return quote == null ? null : ToDto(quote);
    }

    public async Task<LockScreenQuoteDto> CreateAsync(
        string userId,
        CreateLockScreenQuoteRequest request,
        CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        await EnsureSeedAsync(uid, ct);
        var text = LockScreenQuoteRules.NormalizeText(request.Text);
        var author = LockScreenQuoteRules.NormalizeAuthor(request.Author);
        var maxOrder = await _context.LockScreenQuotes
            .Find(q => q.UserId == uid)
            .SortByDescending(q => q.Order)
            .Limit(1)
            .FirstOrDefaultAsync(ct);
        var quote = new LockScreenQuote
        {
            UserId = uid,
            Text = text,
            Author = author,
            Order = (maxOrder?.Order ?? -1) + 1,
            CreatedAt = DateTime.UtcNow,
        };
        await _context.LockScreenQuotes.InsertOneAsync(quote, cancellationToken: ct);
        return ToDto(quote);
    }

    public async Task<LockScreenQuoteDto> ReplaceAsync(
        string id,
        string userId,
        ReplaceLockScreenQuoteRequest request,
        CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var quote = await FindOwnedAsync(id, uid, ct)
            ?? throw new NotFoundException("LockScreenQuote", id);
        quote.Text = LockScreenQuoteRules.NormalizeText(request.Text);
        quote.Author = LockScreenQuoteRules.NormalizeAuthor(request.Author);
        quote.UpdatedAt = DateTime.UtcNow;
        await _context.LockScreenQuotes.ReplaceOneAsync(q => q.Id == quote.Id && q.UserId == uid, quote, cancellationToken: ct);
        return ToDto(quote);
    }

    public async Task DeleteAsync(string id, string userId, CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var result = await _context.LockScreenQuotes.DeleteOneAsync(q => q.Id == id && q.UserId == uid, ct);
        if (result.DeletedCount == 0)
            throw new NotFoundException("LockScreenQuote", id);
    }

    public async Task<LockScreenSettingsDto> GetSettingsAsync(string userId, CancellationToken ct = default)
    {
        var settings = await GetOrCreateSettingsAsync(NormalizeUser(userId), ct);
        return new LockScreenSettingsDto
        {
            TimeoutSeconds = LockScreenQuoteRules.ClampTimeout(settings.TimeoutSeconds),
        };
    }

    public async Task<LockScreenSettingsDto> UpdateSettingsAsync(
        string userId,
        UpdateLockScreenSettingsRequest request,
        CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var settings = await GetOrCreateSettingsAsync(uid, ct);
        if (request.TimeoutSeconds != null)
            settings.TimeoutSeconds = LockScreenQuoteRules.ClampTimeout(request.TimeoutSeconds);
        settings.UpdatedAt = DateTime.UtcNow;
        await _context.LockScreenSettings.ReplaceOneAsync(
            s => s.UserId == uid,
            settings,
            new ReplaceOptions { IsUpsert = true },
            ct);
        return new LockScreenSettingsDto { TimeoutSeconds = settings.TimeoutSeconds };
    }

    /// <summary>
    /// Inserts the curated 100 quotes only when this user has none.
    /// Independent of Database:AutoSeedOnStartup so production stays wipe-safe.
    /// </summary>
    public async Task EnsureSeedAsync(string userId, CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var count = await _context.LockScreenQuotes.CountDocumentsAsync(q => q.UserId == uid, cancellationToken: ct);
        if (count > 0)
            return;

        var seeds = LockScreenQuoteCatalog.Load();
        if (seeds.Count == 0)
        {
            _logger.LogWarning("Lock-screen quote seed catalog is empty");
            return;
        }

        var now = DateTime.UtcNow;
        var docs = seeds.Select((seed, i) => new LockScreenQuote
        {
            UserId = uid,
            Text = seed.Text,
            Author = seed.Author,
            Order = i,
            CreatedAt = now,
        }).ToList();
        await _context.LockScreenQuotes.InsertManyAsync(docs, cancellationToken: ct);
        _logger.LogInformation("Seeded {Count} lock-screen quotes for user {UserId}", docs.Count, uid);
    }

    private async Task<LockScreenQuote?> FindOwnedAsync(string id, string userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        return await _context.LockScreenQuotes
            .Find(q => q.Id == id && q.UserId == userId)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<LockScreenSettings> GetOrCreateSettingsAsync(string userId, CancellationToken ct)
    {
        var existing = await _context.LockScreenSettings
            .Find(s => s.UserId == userId)
            .FirstOrDefaultAsync(ct);
        if (existing != null)
            return existing;

        var created = new LockScreenSettings
        {
            UserId = userId,
            TimeoutSeconds = LockScreenQuoteRules.DefaultTimeoutSeconds,
            UpdatedAt = DateTime.UtcNow,
        };
        try
        {
            await _context.LockScreenSettings.InsertOneAsync(created, cancellationToken: ct);
            return created;
        }
        catch (MongoWriteException)
        {
            return await _context.LockScreenSettings.Find(s => s.UserId == userId).FirstAsync(ct);
        }
    }

    private static LockScreenQuoteDto ToDto(LockScreenQuote quote) => new()
    {
        Id = quote.Id,
        Text = quote.Text,
        Author = quote.Author,
        Order = quote.Order,
        CreatedAt = quote.CreatedAt,
        UpdatedAt = quote.UpdatedAt,
    };

    private static string NormalizeUser(string userId) =>
        string.IsNullOrWhiteSpace(userId) ? "default-user-id" : userId.Trim();
}

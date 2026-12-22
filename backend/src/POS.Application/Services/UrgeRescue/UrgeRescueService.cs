using MongoDB.Driver;
using POS.Application.DTOs.UrgeRescue;
using POS.Core.Entities.UrgeRescue;
using POS.Core.Exceptions;
using POS.Infrastructure.Data;

namespace POS.Application.Services.UrgeRescue;

public class UrgeRescueService
{
    public const int MaxWhyLength = 400;
    private static readonly HashSet<string> AllowedSources = new(StringComparer.OrdinalIgnoreCase)
    {
        "home", "lock", "overlay", "unknown"
    };

    private readonly MongoDbContext _context;

    public UrgeRescueService(MongoDbContext context)
    {
        _context = context;
    }

    public async Task<UrgeRescueSummaryDto> GetSummaryAsync(string userId, string? localDate, CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var today = ResolveLocalDate(localDate);
        var settings = await GetOrCreateSettingsAsync(uid, ct);
        var wins = await _context.UrgeRescueWins
            .Find(w => w.UserId == uid)
            .ToListAsync(ct);

        return new UrgeRescueSummaryDto
        {
            WhyText = settings.WhyText,
            Streak = UrgeRescueStreak.Compute(wins.Select(w => w.LocalDate), today),
            WinsToday = wins.Count(w => w.LocalDate == today),
            LastWinAt = wins.Count == 0 ? null : wins.Max(w => w.CreatedAt)
        };
    }

    public async Task<UrgeRescueSettingsDto> GetSettingsAsync(string userId, CancellationToken ct = default)
    {
        var settings = await GetOrCreateSettingsAsync(NormalizeUser(userId), ct);
        return new UrgeRescueSettingsDto { WhyText = settings.WhyText };
    }

    public async Task<UrgeRescueSettingsDto> UpdateSettingsAsync(
        string userId,
        UpdateUrgeRescueSettingsRequest request,
        CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var settings = await GetOrCreateSettingsAsync(uid, ct);
        if (request.WhyText != null)
        {
            var why = request.WhyText.Trim();
            if (why.Length == 0)
                throw new ValidationException("whyText", "Why text cannot be empty.");
            if (why.Length > MaxWhyLength)
                throw new ValidationException("whyText", $"Why text must be {MaxWhyLength} characters or fewer.");
            settings.WhyText = why;
        }

        settings.UpdatedAt = DateTime.UtcNow;
        await _context.UrgeRescueSettings.ReplaceOneAsync(
            s => s.UserId == uid,
            settings,
            new ReplaceOptions { IsUpsert = true },
            ct);

        return new UrgeRescueSettingsDto { WhyText = settings.WhyText };
    }

    public async Task<List<UrgeRescueWinDto>> ListWinsAsync(string userId, CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var wins = await _context.UrgeRescueWins
            .Find(w => w.UserId == uid)
            .SortByDescending(w => w.CreatedAt)
            .Limit(100)
            .ToListAsync(ct);
        return wins.Select(ToDto).ToList();
    }

    public async Task<UrgeRescueWinDto> CreateWinAsync(
        string userId,
        CreateUrgeRescueWinRequest request,
        CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var localDate = ResolveLocalDate(request.LocalDate);
        var source = NormalizeSource(request.Source);
        var duration = Math.Clamp(request.DurationSeconds ?? 0, 0, 24 * 60 * 60);
        var settings = await GetOrCreateSettingsAsync(uid, ct);

        var win = new UrgeRescueWin
        {
            UserId = uid,
            LocalDate = localDate,
            Source = source,
            DurationSeconds = duration,
            CompletedCountdown = request.CompletedCountdown ?? false,
            WhySnapshot = settings.WhyText,
            CreatedAt = DateTime.UtcNow
        };

        await _context.UrgeRescueWins.InsertOneAsync(win, cancellationToken: ct);

        var dates = await _context.UrgeRescueWins
            .Find(w => w.UserId == uid)
            .Project(w => w.LocalDate)
            .ToListAsync(ct);

        var dto = ToDto(win);
        dto.Streak = UrgeRescueStreak.Compute(dates, localDate);
        return dto;
    }

    private async Task<UrgeRescueSettings> GetOrCreateSettingsAsync(string userId, CancellationToken ct)
    {
        var doc = await _context.UrgeRescueSettings.Find(s => s.UserId == userId).FirstOrDefaultAsync(ct);
        if (doc != null)
        {
            if (string.IsNullOrWhiteSpace(doc.WhyText))
                doc.WhyText = UrgeRescueSettings.DefaultWhyText;
            return doc;
        }

        doc = new UrgeRescueSettings { UserId = userId, WhyText = UrgeRescueSettings.DefaultWhyText };
        try
        {
            await _context.UrgeRescueSettings.InsertOneAsync(doc, cancellationToken: ct);
        }
        catch (MongoWriteException)
        {
            doc = await _context.UrgeRescueSettings.Find(s => s.UserId == userId).FirstOrDefaultAsync(ct)
                  ?? doc;
        }

        return doc;
    }

    private static UrgeRescueWinDto ToDto(UrgeRescueWin win) => new()
    {
        Id = win.Id,
        LocalDate = win.LocalDate,
        Source = win.Source,
        DurationSeconds = win.DurationSeconds,
        CompletedCountdown = win.CompletedCountdown,
        WhySnapshot = win.WhySnapshot,
        CreatedAt = win.CreatedAt
    };

    private static string NormalizeUser(string userId) =>
        string.IsNullOrWhiteSpace(userId) ? "default" : userId.Trim();

    private static string ResolveLocalDate(string? localDate) =>
        UrgeRescueStreak.TryNormalizeLocalDate(localDate, out var normalized)
            ? normalized
            : UrgeRescueStreak.UtcToday();

    private static string NormalizeSource(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return "unknown";
        var key = source.Trim().ToLowerInvariant();
        return AllowedSources.Contains(key) ? key : "unknown";
    }
}

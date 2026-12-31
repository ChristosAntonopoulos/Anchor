using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using POS.Application.DTOs.Steps;
using POS.Application.Services.Day;
using POS.Core.Entities.Steps;
using POS.Infrastructure.Data;

namespace POS.Application.Services.Steps;

public class StepsService
{
    private readonly MongoDbContext _context;
    private readonly UserDayClock _clock;
    private readonly ILogger<StepsService> _logger;

    public StepsService(MongoDbContext context, UserDayClock clock, ILogger<StepsService> logger)
    {
        _context = context;
        _clock = clock;
        _logger = logger;
    }

    public async Task<DailyStepDto> ReportAsync(string userId, ReportStepsRequest request, CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var date = StepsRules.NormalizeDate(request.Date);
        var steps = StepsRules.NormalizeSteps(request.Steps);
        var source = StepsRules.NormalizeSource(request.Source);

        var existing = await _context.DailySteps
            .Find(d => d.UserId == uid && d.LocalDate == date)
            .FirstOrDefaultAsync(ct);

        if (existing == null)
        {
            var created = new DailyStep
            {
                UserId = uid,
                LocalDate = date,
                Steps = steps,
                Source = source,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            await _context.DailySteps.InsertOneAsync(created, cancellationToken: ct);
            return ToDto(created);
        }

        if (!StepsRules.IncomingWins(existing.Source, source))
        {
            _logger.LogDebug("Keeping {Source} steps for {Date}; ignoring {Incoming}", existing.Source, date, source);
            return ToDto(existing);
        }

        existing.Steps = steps;
        existing.Source = source;
        existing.UpdatedAt = DateTime.UtcNow;
        await _context.DailySteps.ReplaceOneAsync(
            d => d.Id == existing.Id && d.UserId == uid,
            existing,
            cancellationToken: ct);
        return ToDto(existing);
    }

    public async Task<StepsRangeDto> ListAsync(string userId, string? from, string? to, CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var today = await _clock.GetTodayAsync(uid, ct);
        var (fromDate, toDate) = StepsRules.NormalizeRange(from, to, today);
        var settings = await GetOrCreateSettingsAsync(uid, ct);
        var stored = await _context.DailySteps
            .Find(Builders<DailyStep>.Filter.And(
                Builders<DailyStep>.Filter.Eq(d => d.UserId, uid),
                Builders<DailyStep>.Filter.Gte(d => d.LocalDate, fromDate),
                Builders<DailyStep>.Filter.Lte(d => d.LocalDate, toDate)))
            .ToListAsync(ct);
        var byDate = stored.ToDictionary(d => d.LocalDate, StringComparer.Ordinal);
        var items = StepsRules.DatesInclusive(fromDate, toDate).Select(date =>
        {
            if (byDate.TryGetValue(date, out var row))
                return ToDto(row);
            return new DailyStepDto { Date = date, Steps = 0, Source = string.Empty };
        }).ToList();

        return new StepsRangeDto
        {
            From = fromDate,
            To = toDate,
            DailyGoal = StepsRules.ClampDailyGoal(settings.DailyGoal),
            Items = items,
        };
    }

    public async Task<StepsTodayDto> TodayAsync(string userId, CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var today = (await _clock.GetTodayAsync(uid, ct)).ToString("yyyy-MM-dd");
        var settings = await GetOrCreateSettingsAsync(uid, ct);
        var row = await _context.DailySteps
            .Find(d => d.UserId == uid && d.LocalDate == today)
            .FirstOrDefaultAsync(ct);
        return new StepsTodayDto
        {
            Date = today,
            Steps = row?.Steps ?? 0,
            Source = row?.Source,
            DailyGoal = StepsRules.ClampDailyGoal(settings.DailyGoal),
            UpdatedAt = row?.UpdatedAt,
        };
    }

    public async Task<StepsSettingsDto> GetSettingsAsync(string userId, CancellationToken ct = default)
    {
        var settings = await GetOrCreateSettingsAsync(NormalizeUser(userId), ct);
        return new StepsSettingsDto { DailyGoal = StepsRules.ClampDailyGoal(settings.DailyGoal) };
    }

    public async Task<StepsSettingsDto> UpdateSettingsAsync(
        string userId,
        UpdateStepsSettingsRequest request,
        CancellationToken ct = default)
    {
        var uid = NormalizeUser(userId);
        var settings = await GetOrCreateSettingsAsync(uid, ct);
        settings.DailyGoal = StepsRules.ClampDailyGoal(request.DailyGoal);
        settings.UpdatedAt = DateTime.UtcNow;
        await _context.StepsSettings.ReplaceOneAsync(
            s => s.Id == settings.Id && s.UserId == uid,
            settings,
            cancellationToken: ct);
        return new StepsSettingsDto { DailyGoal = settings.DailyGoal };
    }

    private async Task<StepsSettings> GetOrCreateSettingsAsync(string userId, CancellationToken ct)
    {
        var existing = await _context.StepsSettings.Find(s => s.UserId == userId).FirstOrDefaultAsync(ct);
        if (existing != null)
            return existing;

        var created = new StepsSettings
        {
            UserId = userId,
            DailyGoal = StepsRules.DefaultDailyGoal,
            UpdatedAt = DateTime.UtcNow,
        };
        try
        {
            await _context.StepsSettings.InsertOneAsync(created, cancellationToken: ct);
            return created;
        }
        catch (MongoWriteException)
        {
            return await _context.StepsSettings.Find(s => s.UserId == userId).FirstAsync(ct);
        }
    }

    private static DailyStepDto ToDto(DailyStep row) => new()
    {
        Id = row.Id,
        CreatedAt = row.CreatedAt,
        UpdatedAt = row.UpdatedAt,
        Date = row.LocalDate,
        Steps = row.Steps,
        Source = row.Source,
    };

    private static string NormalizeUser(string userId) =>
        string.IsNullOrWhiteSpace(userId) ? "default" : userId.Trim();
}

using MongoDB.Driver;
using POS.Application.DTOs.Routine;
using POS.Core.Entities.Routine;
using POS.Infrastructure.Data;

namespace POS.Application.Services.Routine;

public class RoutineSettingsService
{
    public const int DefaultReadyCooldownSec = 30;

    private readonly MongoDbContext _context;

    public RoutineSettingsService(MongoDbContext context)
    {
        _context = context;
    }

    public async Task<RoutineSettingsDto> GetAsync(string userId, CancellationToken ct = default)
    {
        var uid = string.IsNullOrWhiteSpace(userId) ? "default" : userId;
        var doc = await _context.RoutineSettings.Find(s => s.UserId == uid).FirstOrDefaultAsync(ct);
        if (doc == null)
        {
            return new RoutineSettingsDto { RoutineReadyCooldownSec = DefaultReadyCooldownSec };
        }

        return new RoutineSettingsDto
        {
            RoutineReadyCooldownSec = NormalizeCooldown(doc.RoutineReadyCooldownSec),
        };
    }

    public async Task<RoutineSettingsDto> UpdateAsync(
        string userId,
        UpdateRoutineSettingsRequest request,
        CancellationToken ct = default)
    {
        var uid = string.IsNullOrWhiteSpace(userId) ? "default" : userId;
        var doc = await _context.RoutineSettings.Find(s => s.UserId == uid).FirstOrDefaultAsync(ct);
        if (doc == null)
        {
            doc = new RoutineSettings { UserId = uid };
        }

        if (request.RoutineReadyCooldownSec.HasValue)
            doc.RoutineReadyCooldownSec = NormalizeCooldown(request.RoutineReadyCooldownSec.Value);

        doc.UpdatedAt = DateTime.UtcNow;
        await _context.RoutineSettings.ReplaceOneAsync(
            s => s.UserId == uid,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);

        return new RoutineSettingsDto
        {
            RoutineReadyCooldownSec = NormalizeCooldown(doc.RoutineReadyCooldownSec),
        };
    }

    private static int NormalizeCooldown(int value) =>
        Math.Clamp(value, 0, 600);
}

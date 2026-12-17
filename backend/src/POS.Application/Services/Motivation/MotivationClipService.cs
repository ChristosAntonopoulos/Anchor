using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GridFS;
using POS.Application.DTOs.Motivation;
using POS.Core.Entities.Motivation;
using POS.Infrastructure.Data;

namespace POS.Application.Services.Motivation;

public class MotivationClipService
{
    public const string BucketName = "motivationClips";

    private readonly MongoDbContext _context;
    private readonly IMongoDatabase _database;
    private readonly ILogger<MotivationClipService> _logger;

    public MotivationClipService(
        MongoDbContext context,
        IMongoDatabase database,
        ILogger<MotivationClipService> logger)
    {
        _context = context;
        _database = database;
        _logger = logger;
    }

    public async Task<List<MotivationClipDto>> ListAsync(CancellationToken ct = default)
    {
        await EnsureSeedAsync(ct);
        var clips = await _context.MotivationClips
            .Find(FilterDefinition<MotivationClip>.Empty)
            .SortBy(c => c.Order)
            .ThenBy(c => c.CreatedAt)
            .ToListAsync(ct);
        return clips.Select(ToDto).ToList();
    }

    public async Task<MotivationClipDto?> GetAsync(string id, CancellationToken ct = default)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var clip = await _context.MotivationClips.Find(c => c.Id == id).FirstOrDefaultAsync(ct);
        return clip == null ? null : ToDto(clip);
    }

    public async Task<MotivationClipDto?> FindBySourceUrlAsync(string sourceUrl, CancellationToken ct = default)
    {
        var key = (sourceUrl ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(key)) return null;
        var clip = await _context.MotivationClips
            .Find(c => c.SourceUrl == key)
            .FirstOrDefaultAsync(ct);
        return clip == null ? null : ToDto(clip);
    }

    public async Task<MotivationClipDto> CreateAsync(
        string title,
        string sourceUrl,
        string fileName,
        int durationSec,
        Stream fileStream,
        CancellationToken ct = default)
    {
        var bucket = CreateBucket();
        var safeName = string.IsNullOrWhiteSpace(fileName) ? "clip.mp4" : Path.GetFileName(fileName);
        var gridFsId = await bucket.UploadFromStreamAsync(safeName, fileStream, cancellationToken: ct);

        var maxOrder = await _context.MotivationClips
            .Find(FilterDefinition<MotivationClip>.Empty)
            .SortByDescending(c => c.Order)
            .Limit(1)
            .Project(c => c.Order)
            .FirstOrDefaultAsync(ct);

        var clip = new MotivationClip
        {
            Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(safeName) : title.Trim(),
            SourceUrl = (sourceUrl ?? string.Empty).Trim(),
            FileName = safeName,
            DurationSec = Math.Max(0, durationSec),
            Order = maxOrder + 1,
            Enabled = true,
            GridFsId = gridFsId,
            CreatedAt = DateTime.UtcNow,
        };

        try
        {
            await _context.MotivationClips.InsertOneAsync(clip, cancellationToken: ct);
        }
        catch
        {
            await DeleteGridFsQuietlyAsync(bucket, gridFsId, ct);
            throw;
        }

        _logger.LogInformation("Created motivation clip {Id} ({FileName})", clip.Id, clip.FileName);
        return ToDto(clip);
    }

    public async Task<List<MotivationClipDto>> ReorderAsync(IReadOnlyList<string> ids, CancellationToken ct = default)
    {
        if (ids == null || ids.Count == 0)
            return await ListAsync(ct);

        var seen = new HashSet<string>();
        var order = 0;
        foreach (var id in ids)
        {
            if (string.IsNullOrWhiteSpace(id) || !ObjectId.TryParse(id, out _) || !seen.Add(id))
                continue;
            await _context.MotivationClips.UpdateOneAsync(
                c => c.Id == id,
                Builders<MotivationClip>.Update.Set(c => c.Order, order),
                cancellationToken: ct);
            order++;
        }

        return await ListAsync(ct);
    }

    public async Task<MotivationSettingsDto> GetSettingsAsync(string userId, CancellationToken ct = default)
    {
        var uid = string.IsNullOrWhiteSpace(userId) ? "default" : userId;
        var doc = await _context.MotivationSettings.Find(s => s.UserId == uid).FirstOrDefaultAsync(ct);
        if (doc == null)
        {
            return new MotivationSettingsDto { MorningBackgroundEnabled = true };
        }

        return new MotivationSettingsDto { MorningBackgroundEnabled = doc.MorningBackgroundEnabled };
    }

    public async Task<MotivationSettingsDto> UpdateSettingsAsync(
        string userId,
        UpdateMotivationSettingsRequest request,
        CancellationToken ct = default)
    {
        var uid = string.IsNullOrWhiteSpace(userId) ? "default" : userId;
        var doc = await _context.MotivationSettings.Find(s => s.UserId == uid).FirstOrDefaultAsync(ct);
        if (doc == null)
        {
            doc = new MotivationSettings { UserId = uid };
        }

        if (request.MorningBackgroundEnabled.HasValue)
            doc.MorningBackgroundEnabled = request.MorningBackgroundEnabled.Value;
        doc.UpdatedAt = DateTime.UtcNow;

        await _context.MotivationSettings.ReplaceOneAsync(
            s => s.UserId == uid,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);

        return new MotivationSettingsDto { MorningBackgroundEnabled = doc.MorningBackgroundEnabled };
    }

    public async Task<MotivationClipDto?> PatchAsync(
        string id,
        PatchMotivationClipRequest request,
        CancellationToken ct = default)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var clip = await _context.MotivationClips.Find(c => c.Id == id).FirstOrDefaultAsync(ct);
        if (clip == null) return null;

        if (request.Title != null) clip.Title = request.Title.Trim();
        if (request.Order.HasValue) clip.Order = request.Order.Value;
        if (request.Enabled.HasValue) clip.Enabled = request.Enabled.Value;

        await _context.MotivationClips.ReplaceOneAsync(c => c.Id == id, clip, cancellationToken: ct);
        return ToDto(clip);
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken ct = default)
    {
        if (!ObjectId.TryParse(id, out _)) return false;
        var clip = await _context.MotivationClips.Find(c => c.Id == id).FirstOrDefaultAsync(ct);
        if (clip == null) return false;

        await _context.MotivationClips.DeleteOneAsync(c => c.Id == id, ct);
        await DeleteGridFsQuietlyAsync(CreateBucket(), clip.GridFsId, ct);
        return true;
    }

    public async Task<(Stream Stream, string FileName, long Length)?> OpenStreamAsync(
        string id,
        CancellationToken ct = default)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var clip = await _context.MotivationClips.Find(c => c.Id == id).FirstOrDefaultAsync(ct);
        if (clip == null) return null;

        var bucket = CreateBucket();
        try
        {
            var stream = await bucket.OpenDownloadStreamAsync(clip.GridFsId, cancellationToken: ct);
            return (stream, clip.FileName, stream.Length);
        }
        catch (GridFSFileNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// Seeds one short royalty-free test clip when the playlist is empty.
    /// Does not wipe or re-seed when clips already exist.
    /// </summary>
    public async Task EnsureSeedAsync(CancellationToken ct = default)
    {
        var any = await _context.MotivationClips.Find(FilterDefinition<MotivationClip>.Empty).Limit(1).AnyAsync(ct);
        if (any) return;

        var path = ResolveSeedPath();
        if (path == null || !File.Exists(path))
        {
            _logger.LogWarning("Motivation seed clip missing; playlist stays empty until upload");
            return;
        }

        await using var fs = File.OpenRead(path);
        await CreateAsync(
            title: "Sample motivation",
            sourceUrl: "seed://motivation-sample",
            fileName: "motivation-sample.mp4",
            durationSec: 3,
            fileStream: fs,
            ct: ct);
        _logger.LogInformation("Seeded default motivation clip from {Path}", path);
    }

    private static string? ResolveSeedPath()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "SeedAssets", "motivation-sample.mp4"),
            Path.Combine(Directory.GetCurrentDirectory(), "SeedAssets", "motivation-sample.mp4"),
            Path.Combine(AppContext.BaseDirectory, "motivation-sample.mp4"),
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private IGridFSBucket CreateBucket() =>
        new GridFSBucket(_database, new GridFSBucketOptions { BucketName = BucketName });

    private async Task DeleteGridFsQuietlyAsync(IGridFSBucket bucket, ObjectId id, CancellationToken ct)
    {
        try
        {
            await bucket.DeleteAsync(id, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not delete motivation GridFS file {Id}", id);
        }
    }

    private static MotivationClipDto ToDto(MotivationClip c) =>
        new()
        {
            Id = c.Id,
            Title = c.Title,
            SourceUrl = c.SourceUrl,
            FileName = c.FileName,
            DurationSec = c.DurationSec,
            Order = c.Order,
            Enabled = c.Enabled,
            CreatedAt = c.CreatedAt,
        };
}

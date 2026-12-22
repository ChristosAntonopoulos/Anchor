using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GridFS;
using POS.Application.DTOs.Gym;
using POS.Core.Entities.Gym;
using POS.Infrastructure.Data;

namespace POS.Application.Services.Gym;

public class GymVideoService
{
    public const string BucketName = "gymVideos";
    public const long MaxVideoBytes = 400_000_000;

    private readonly MongoDbContext _context;
    private readonly IMongoDatabase _database;
    private readonly ILogger<GymVideoService> _logger;

    public GymVideoService(
        MongoDbContext context,
        IMongoDatabase database,
        ILogger<GymVideoService> logger)
    {
        _context = context;
        _database = database;
        _logger = logger;
    }

    public async Task<List<GymVideoDto>> ListAsync(CancellationToken ct = default)
    {
        var videos = await _context.GymVideos
            .Find(FilterDefinition<GymVideo>.Empty)
            .SortByDescending(v => v.CreatedAt)
            .ToListAsync(ct);
        return videos.Select(ToDto).ToList();
    }

    public async Task<GymVideoDto?> GetAsync(string id, CancellationToken ct = default)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var video = await _context.GymVideos.Find(v => v.Id == id).FirstOrDefaultAsync(ct);
        return video == null ? null : ToDto(video);
    }

    public async Task<GymVideoDto> CreateAsync(
        string title,
        string category,
        IEnumerable<string>? tags,
        string difficulty,
        int durationSec,
        string description,
        string fileName,
        long fileSizeBytes,
        Stream fileStream,
        CancellationToken ct = default)
    {
        var bucket = CreateBucket();
        var safeName = string.IsNullOrWhiteSpace(fileName) ? "workout.mp4" : Path.GetFileName(fileName);
        var gridFsId = await bucket.UploadFromStreamAsync(safeName, fileStream, cancellationToken: ct);

        var video = new GymVideo
        {
            Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(safeName) : title.Trim(),
            Category = NormalizeToken(category),
            Tags = NormalizeTags(tags),
            Difficulty = NormalizeToken(difficulty),
            DurationSec = Math.Max(0, durationSec),
            Description = (description ?? string.Empty).Trim(),
            FileName = safeName,
            FileSizeBytes = Math.Max(0, fileSizeBytes),
            GridFsId = gridFsId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        try
        {
            await _context.GymVideos.InsertOneAsync(video, cancellationToken: ct);
        }
        catch
        {
            await DeleteGridFsQuietlyAsync(bucket, gridFsId, ct);
            throw;
        }

        _logger.LogInformation("Created gym video {Id} ({FileName}, {Bytes} bytes)", video.Id, video.FileName, video.FileSizeBytes);
        return ToDto(video);
    }

    public async Task<GymVideoDto?> PatchAsync(
        string id,
        PatchGymVideoRequest request,
        CancellationToken ct = default)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var video = await _context.GymVideos.Find(v => v.Id == id).FirstOrDefaultAsync(ct);
        if (video == null) return null;

        if (request.Title != null) video.Title = request.Title.Trim();
        if (request.Category != null) video.Category = NormalizeToken(request.Category);
        if (request.Tags != null) video.Tags = NormalizeTags(request.Tags);
        if (request.Difficulty != null) video.Difficulty = NormalizeToken(request.Difficulty);
        if (request.DurationSec.HasValue) video.DurationSec = Math.Max(0, request.DurationSec.Value);
        if (request.Description != null) video.Description = request.Description.Trim();
        video.UpdatedAt = DateTime.UtcNow;

        await _context.GymVideos.ReplaceOneAsync(v => v.Id == id, video, cancellationToken: ct);
        return ToDto(video);
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken ct = default)
    {
        if (!ObjectId.TryParse(id, out _)) return false;
        var video = await _context.GymVideos.Find(v => v.Id == id).FirstOrDefaultAsync(ct);
        if (video == null) return false;

        await _context.GymVideos.DeleteOneAsync(v => v.Id == id, ct);
        await DeleteGridFsQuietlyAsync(CreateBucket(), video.GridFsId, ct);
        return true;
    }

    public async Task<(Stream Stream, string FileName, long Length)?> OpenStreamAsync(
        string id,
        CancellationToken ct = default)
    {
        if (!ObjectId.TryParse(id, out _)) return null;
        var video = await _context.GymVideos.Find(v => v.Id == id).FirstOrDefaultAsync(ct);
        if (video == null) return null;

        var bucket = CreateBucket();
        try
        {
            // Seekable is required for HTTP Range scrubbing; default GridFS streams are forward-only.
            var stream = await bucket.OpenDownloadStreamAsync(
                video.GridFsId,
                new GridFSDownloadOptions { Seekable = true },
                ct);
            return (stream, video.FileName, stream.Length);
        }
        catch (GridFSFileNotFoundException)
        {
            return null;
        }
    }

    private IGridFSBucket CreateBucket() =>
        new GridFSBucket(_database, new GridFSBucketOptions { BucketName = BucketName, ChunkSizeBytes = 1024 * 1024 });

    private async Task DeleteGridFsQuietlyAsync(IGridFSBucket bucket, ObjectId id, CancellationToken ct)
    {
        try
        {
            await bucket.DeleteAsync(id, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not delete gym GridFS file {Id}", id);
        }
    }

    internal static string NormalizeToken(string? value) =>
        (value ?? string.Empty).Trim().ToLowerInvariant();

    internal static List<string> NormalizeTags(IEnumerable<string>? tags)
    {
        if (tags == null) return new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var raw in tags)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var token = NormalizeToken(part);
                if (token.Length == 0 || !seen.Add(token)) continue;
                result.Add(token);
            }
        }
        return result;
    }

    private static GymVideoDto ToDto(GymVideo v) =>
        new()
        {
            Id = v.Id,
            Title = v.Title,
            Category = v.Category,
            Tags = v.Tags ?? new List<string>(),
            Difficulty = v.Difficulty,
            DurationSec = v.DurationSec,
            Description = v.Description,
            FileName = v.FileName,
            FileSizeBytes = v.FileSizeBytes,
            CreatedAt = v.CreatedAt,
            UpdatedAt = v.UpdatedAt,
        };
}

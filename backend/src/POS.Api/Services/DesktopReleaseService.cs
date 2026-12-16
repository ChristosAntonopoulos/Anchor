using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.GridFS;

namespace POS.Api.Services;

/// <summary>
/// Stores the current Windows desktop agent zip in GridFS (survives pod restarts).
/// </summary>
public class DesktopReleaseService
{
    public const string BucketName = "desktopReleaseZips";
    private const string CurrentId = "current";

    private readonly IMongoDatabase _database;
    private readonly ILogger<DesktopReleaseService> _logger;

    public DesktopReleaseService(IMongoDatabase database, ILogger<DesktopReleaseService> logger)
    {
        _database = database;
        _logger = logger;
    }

    public async Task<DesktopReleaseInfo?> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var document = await CurrentCollection()
            .Find(Builders<BsonDocument>.Filter.Eq("_id", CurrentId))
            .FirstOrDefaultAsync(cancellationToken);

        if (document == null)
        {
            return null;
        }

        return new DesktopReleaseInfo(
            document["version"].AsString,
            document["versionCode"].ToInt32(),
            document["gridFsId"].AsObjectId,
            document["releasedAt"].ToUniversalTime(),
            document.Contains("fileName") ? document["fileName"].AsString : $"Anchor.Desktop-{document["version"].AsString}.zip");
    }

    public async Task<DesktopReleaseInfo> PublishAsync(
        string version,
        int versionCode,
        string fileName,
        Stream zipStream,
        CancellationToken cancellationToken)
    {
        var current = await GetCurrentAsync(cancellationToken);
        if (current != null && versionCode < current.VersionCode)
        {
            throw new OlderDesktopReleaseException(current.VersionCode);
        }

        var bucket = CreateBucket();
        ObjectId gridFsId;
        var safeName = string.IsNullOrWhiteSpace(fileName)
            ? $"Anchor.Desktop-{version}.zip"
            : fileName.Trim();
        try
        {
            gridFsId = await bucket.UploadFromStreamAsync(
                safeName,
                zipStream,
                cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to store desktop release {VersionCode}", versionCode);
            throw;
        }

        var releasedAt = DateTime.UtcNow;
        var document = new BsonDocument
        {
            { "_id", CurrentId },
            { "version", version },
            { "versionCode", versionCode },
            { "gridFsId", gridFsId },
            { "fileName", safeName },
            { "releasedAt", releasedAt }
        };

        try
        {
            await CurrentCollection().ReplaceOneAsync(
                Builders<BsonDocument>.Filter.Eq("_id", CurrentId),
                document,
                new ReplaceOptions { IsUpsert = true },
                cancellationToken);
        }
        catch
        {
            await DeleteQuietlyAsync(bucket, gridFsId, cancellationToken);
            throw;
        }

        if (current != null && current.GridFsId != gridFsId)
        {
            await DeleteQuietlyAsync(bucket, current.GridFsId, cancellationToken);
        }

        _logger.LogInformation("Published desktop release {Version} ({VersionCode})", version, versionCode);
        return new DesktopReleaseInfo(version, versionCode, gridFsId, releasedAt, safeName);
    }

    public async Task<Stream> OpenZipAsync(ObjectId gridFsId, CancellationToken cancellationToken)
    {
        return await CreateBucket().OpenDownloadStreamAsync(gridFsId, cancellationToken: cancellationToken);
    }

    private IMongoCollection<BsonDocument> CurrentCollection()
        => _database.GetCollection<BsonDocument>("desktopReleases");

    private GridFSBucket CreateBucket()
        => new(_database, new GridFSBucketOptions { BucketName = BucketName });

    private async Task DeleteQuietlyAsync(GridFSBucket bucket, ObjectId gridFsId, CancellationToken cancellationToken)
    {
        try
        {
            await bucket.DeleteAsync(gridFsId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not delete previous desktop release file {GridFsId}", gridFsId);
        }
    }
}

public sealed record DesktopReleaseInfo(
    string Version,
    int VersionCode,
    ObjectId GridFsId,
    DateTime ReleasedAt,
    string FileName);

public sealed class OlderDesktopReleaseException : Exception
{
    public OlderDesktopReleaseException(int currentVersionCode)
        : base($"Desktop version {currentVersionCode} is already published.")
    {
        CurrentVersionCode = currentVersionCode;
    }

    public int CurrentVersionCode { get; }
}

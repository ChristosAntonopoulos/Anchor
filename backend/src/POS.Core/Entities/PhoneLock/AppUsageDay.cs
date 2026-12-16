using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.PhoneLock;

[BsonIgnoreExtraElements]
public class AppUsageDay : EntityBase
{
    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty;

    /// <summary>Empty = legacy phone aggregate row; otherwise a stable device id.</summary>
    [BsonElement("deviceId")]
    public string DeviceId { get; set; } = string.Empty;

    /// <summary>android | windows | …</summary>
    [BsonElement("platform")]
    public string Platform { get; set; } = string.Empty;

    [BsonElement("packages")]
    public List<AppUsagePackage> Packages { get; set; } = new();

    [BsonElement("reportedAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime ReportedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class AppUsagePackage
{
    [BsonElement("packageName")]
    public string PackageName { get; set; } = string.Empty;

    /// <summary>Optional category from desktop (process / domain / other).</summary>
    [BsonElement("category")]
    public string Category { get; set; } = string.Empty;

    [BsonElement("usedMinutes")]
    public double UsedMinutes { get; set; }
}

using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.LockScreen;

/// <summary>
/// Per-user lock-face preferences. One document per userId.
/// </summary>
[BsonIgnoreExtraElements]
public class LockScreenSettings
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    [BsonElement("userId")]
    public string UserId { get; set; } = string.Empty;

    /// <summary>Seconds of lock-face inactivity before dim / release. Default 18.</summary>
    [BsonElement("timeoutSeconds")]
    public int TimeoutSeconds { get; set; } = 18;

    [BsonElement("updatedAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

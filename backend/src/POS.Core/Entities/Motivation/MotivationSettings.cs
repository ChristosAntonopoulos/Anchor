using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Motivation;

/// <summary>
/// Singleton-ish motivation preferences (one doc per userId).
/// </summary>
[BsonIgnoreExtraElements]
public class MotivationSettings
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    [BsonElement("userId")]
    public string UserId { get; set; } = "default";

    [BsonElement("morningBackgroundEnabled")]
    public bool MorningBackgroundEnabled { get; set; } = true;

    [BsonElement("updatedAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

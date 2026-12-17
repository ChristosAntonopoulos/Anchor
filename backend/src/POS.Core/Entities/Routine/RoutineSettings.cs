using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Routine;

/// <summary>Singleton-ish routine player settings (one doc per userId).</summary>
[BsonIgnoreExtraElements]
public class RoutineSettings
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    [BsonElement("userId")]
    public string UserId { get; set; } = "default";

    /// <summary>Seconds Ready stays disabled after each step starts. Default 30.</summary>
    [BsonElement("routineReadyCooldownSec")]
    public int RoutineReadyCooldownSec { get; set; } = 30;

    [BsonElement("updatedAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

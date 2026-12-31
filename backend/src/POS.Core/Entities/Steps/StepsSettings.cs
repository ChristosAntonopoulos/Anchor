using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Steps;

/// <summary>
/// Per-user step preferences. Daily goal is stored data, not a UI constant.
/// </summary>
[BsonIgnoreExtraElements]
public class StepsSettings
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    [BsonElement("userId")]
    public string UserId { get; set; } = string.Empty;

    [BsonElement("dailyGoal")]
    public int DailyGoal { get; set; } = 8000;

    [BsonElement("updatedAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

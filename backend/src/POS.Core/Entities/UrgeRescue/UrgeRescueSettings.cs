using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.UrgeRescue;

/// <summary>
/// Per-user Urge Rescue preferences. One document per userId.
/// </summary>
[BsonIgnoreExtraElements]
public class UrgeRescueSettings
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    [BsonElement("userId")]
    public string UserId { get; set; } = "default";

    /// <summary>Personal reason shown on the Urge Rescue screen.</summary>
    [BsonElement("whyText")]
    public string WhyText { get; set; } = UrgeRescueSettings.DefaultWhyText;

    [BsonElement("updatedAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public const string DefaultWhyText =
        "I stay in control. This urge will pass, and I keep the life I am building.";
}

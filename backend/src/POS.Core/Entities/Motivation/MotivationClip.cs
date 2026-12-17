using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Motivation;

/// <summary>
/// Motivation playlist clip. Bytes live in GridFS (Mongo PVC); metadata here.
/// </summary>
[BsonIgnoreExtraElements]
public class MotivationClip
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    [BsonElement("title")]
    public string Title { get; set; } = string.Empty;

    [BsonElement("sourceUrl")]
    public string SourceUrl { get; set; } = string.Empty;

    [BsonElement("fileName")]
    public string FileName { get; set; } = string.Empty;

    [BsonElement("durationSec")]
    public int DurationSec { get; set; }

    [BsonElement("order")]
    public int Order { get; set; }

    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;

    [BsonElement("gridFsId")]
    public ObjectId GridFsId { get; set; }

    [BsonElement("createdAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

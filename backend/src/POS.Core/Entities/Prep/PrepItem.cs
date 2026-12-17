using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Prep;

/// <summary>Data-driven prep-for-tomorrow checklist item.</summary>
[BsonIgnoreExtraElements]
public class PrepItem : EntityBase
{
    [BsonElement("title")]
    public string Title { get; set; } = string.Empty;

    [BsonElement("order")]
    public int Order { get; set; }

    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;
}

using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.LockScreen;

/// <summary>
/// One lock-screen quote. Managed as data so the phone never hardcodes the catalog.
/// </summary>
[BsonIgnoreExtraElements]
public class LockScreenQuote : EntityBase
{
    [BsonElement("text")]
    public string Text { get; set; } = string.Empty;

    [BsonElement("author")]
    public string Author { get; set; } = string.Empty;

    [BsonElement("order")]
    public int Order { get; set; }
}

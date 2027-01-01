using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Money;

/// <summary>
/// User-owned spending envelope category. Assistant and the phone app change these via API.
/// </summary>
public class MoneyCategory : EntityBase
{
    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("icon")]
    public string Icon { get; set; } = string.Empty;

    [BsonElement("color")]
    public string Color { get; set; } = string.Empty;

    /// <summary>need, want, or savings</summary>
    [BsonElement("group")]
    public string Group { get; set; } = "want";

    [BsonElement("sortOrder")]
    public int SortOrder { get; set; }

    [BsonElement("archived")]
    public bool Archived { get; set; }
}

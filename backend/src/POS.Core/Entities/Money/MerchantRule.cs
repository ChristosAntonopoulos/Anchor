using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Money;

/// <summary>
/// Maps a normalised merchant name to a money category.
/// </summary>
public class MerchantRule : EntityBase
{
    [BsonElement("pattern")]
    public string Pattern { get; set; } = string.Empty;

    [BsonElement("categoryId")]
    public string CategoryId { get; set; } = string.Empty;
}

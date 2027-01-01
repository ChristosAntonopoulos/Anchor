using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Money;

/// <summary>
/// Money assigned to a category envelope for one calendar month (YYYY-MM).
/// </summary>
public class EnvelopeAssignment : EntityBase
{
    [BsonElement("month")]
    public string Month { get; set; } = string.Empty;

    [BsonElement("categoryId")]
    public string CategoryId { get; set; } = string.Empty;

    [BsonElement("assigned")]
    public decimal Assigned { get; set; }
}

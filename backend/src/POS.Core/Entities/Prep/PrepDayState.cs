using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Prep;

/// <summary>Daily tick state for prep items (localDate YYYY-MM-DD).</summary>
[BsonIgnoreExtraElements]
public class PrepDayState : EntityBase
{
    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty;

    /// <summary>Prep item ids checked for this local date.</summary>
    [BsonElement("checkedItemIds")]
    public List<string> CheckedItemIds { get; set; } = new();
}

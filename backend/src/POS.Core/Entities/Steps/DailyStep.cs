using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.Steps;

/// <summary>
/// One local-calendar-day step total for a user. Date is YYYY-MM-DD in the user's timezone.
/// </summary>
public class DailyStep : EntityBase
{
    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty;

    [BsonElement("steps")]
    public int Steps { get; set; }

    /// <summary>health_connect | step_counter | manual</summary>
    [BsonElement("source")]
    public string Source { get; set; } = "health_connect";
}

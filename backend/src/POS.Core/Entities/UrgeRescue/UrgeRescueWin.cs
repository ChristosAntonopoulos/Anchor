using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.UrgeRescue;

/// <summary>
/// Logged when the user taps Urge passed. Used for the nightly streak.
/// </summary>
public class UrgeRescueWin : EntityBase
{
    /// <summary>Calendar day on the phone, YYYY-MM-DD.</summary>
    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty;

    /// <summary>Where the session was opened: home, lock, overlay, unknown.</summary>
    [BsonElement("source")]
    public string Source { get; set; } = "unknown";

    [BsonElement("durationSeconds")]
    public int DurationSeconds { get; set; }

    [BsonElement("completedCountdown")]
    public bool CompletedCountdown { get; set; }

    [BsonElement("whySnapshot")]
    public string WhySnapshot { get; set; } = string.Empty;
}

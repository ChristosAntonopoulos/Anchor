using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.PhoneLock;

[BsonIgnoreExtraElements]
public class OnTrackCheckIn : EntityBase
{
    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty;

    [BsonElement("promptId")]
    public string PromptId { get; set; } = string.Empty;

    /// <summary>yes | no | miss</summary>
    [BsonElement("answer")]
    public string Answer { get; set; } = string.Empty;

    [BsonElement("shownAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? ShownAtUtc { get; set; }

    [BsonElement("answeredAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime AnsweredAtUtc { get; set; }

    [BsonElement("triggeredLock")]
    public bool TriggeredLock { get; set; }

    [BsonElement("deviceId")]
    public string DeviceId { get; set; } = string.Empty;

    [BsonElement("platform")]
    public string Platform { get; set; } = string.Empty;
}

using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.PhoneLock;

/// <summary>Registered physical unlock key (NFC tag UID or QR/barcode payload).</summary>
[BsonIgnoreExtraElements]
public class PhoneLockKey : EntityBase
{
    [BsonElement("kind")]
    public string Kind { get; set; } = "qr"; // nfc | qr

    [BsonElement("label")]
    public string Label { get; set; } = "Physical key";

    /// <summary>Normalized secret/token or NFC UID (uppercase hex).</summary>
    [BsonElement("token")]
    public string Token { get; set; } = string.Empty;

    [BsonElement("active")]
    public bool Active { get; set; } = true;

    [BsonElement("rotatedAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? RotatedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class PhoneLockPendingChange : EntityBase
{
    [BsonElement("patchJson")]
    public string PatchJson { get; set; } = "{}";

    [BsonElement("summary")]
    public string Summary { get; set; } = string.Empty;

    [BsonElement("queuedAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime QueuedAtUtc { get; set; } = DateTime.UtcNow;

    [BsonElement("appliesAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime AppliesAtUtc { get; set; }

    [BsonElement("status")]
    public string Status { get; set; } = "pending"; // pending | applied | cancelled

    [BsonElement("cancelledAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? CancelledAtUtc { get; set; }

    [BsonElement("appliedAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? AppliedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class PhoneLockEmergencyPassLog : EntityBase
{
    [BsonElement("weekKey")]
    public string WeekKey { get; set; } = string.Empty; // e.g. 2026-W12 (Athens)

    [BsonElement("usedAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime UsedAtUtc { get; set; } = DateTime.UtcNow;

    [BsonElement("minutes")]
    public int Minutes { get; set; }

    [BsonElement("source")]
    public string Source { get; set; } = "in_app";

    [BsonElement("note")]
    public string? Note { get; set; }
}

[BsonIgnoreExtraElements]
public class PhoneLockFocusSession : EntityBase
{
    [BsonElement("startedAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;

    [BsonElement("endsAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime EndsAtUtc { get; set; }

    [BsonElement("minutes")]
    public int Minutes { get; set; }

    [BsonElement("status")]
    public string Status { get; set; } = "active"; // active | completed | failed | cancelled

    [BsonElement("failedPackage")]
    public string? FailedPackage { get; set; }

    [BsonElement("finishedNote")]
    public string? FinishedNote { get; set; }

    [BsonElement("endedAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? EndedAtUtc { get; set; }
}

[BsonIgnoreExtraElements]
public class PhoneLockDailyCounters : EntityBase
{
    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty;

    [BsonElement("deviceUnlocks")]
    public int DeviceUnlocks { get; set; }

    [BsonElement("appOpens")]
    public Dictionary<string, int> AppOpens { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [BsonElement("frictionOpens")]
    public Dictionary<string, int> FrictionOpens { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [BsonElement("lockTriggered")]
    public bool LockTriggered { get; set; }
}

[BsonIgnoreExtraElements]
public class PhoneLockConsequenceDay : EntityBase
{
    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty;

    [BsonElement("sourceDate")]
    public string SourceDate { get; set; } = string.Empty;

    [BsonElement("missedHabits")]
    public List<string> MissedHabits { get; set; } = new();

    [BsonElement("missedChecklist")]
    public List<string> MissedChecklist { get; set; } = new();

    [BsonElement("bedtimeEarlierMinutes")]
    public int BedtimeEarlierMinutes { get; set; }

    [BsonElement("capsPercentReduction")]
    public int CapsPercentReduction { get; set; }

    [BsonElement("summary")]
    public string Summary { get; set; } = string.Empty;

    [BsonElement("active")]
    public bool Active { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class PhoneLockEventLog : EntityBase
{
    [BsonElement("kind")]
    public string Kind { get; set; } = string.Empty;

    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty;

    [BsonElement("payloadJson")]
    public string PayloadJson { get; set; } = "{}";

    [BsonElement("atUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime AtUtc { get; set; } = DateTime.UtcNow;
}

[BsonIgnoreExtraElements]
public class PhoneLockOverrideLog : EntityBase
{
    /// <summary>pause | permanent_request | permanent_apply | permanent_cancel</summary>
    [BsonElement("kind")]
    public string Kind { get; set; } = string.Empty;

    [BsonElement("localDate")]
    public string LocalDate { get; set; } = string.Empty;

    [BsonElement("phraseMatched")]
    public bool PhraseMatched { get; set; }

    [BsonElement("source")]
    public string Source { get; set; } = string.Empty;

    [BsonElement("note")]
    public string? Note { get; set; }

    [BsonElement("atUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime AtUtc { get; set; } = DateTime.UtcNow;

    [BsonElement("appliesAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? AppliesAtUtc { get; set; }

    [BsonElement("pauseUntilUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? PauseUntilUtc { get; set; }
}

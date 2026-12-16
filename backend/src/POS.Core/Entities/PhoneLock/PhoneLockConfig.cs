using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.PhoneLock;

/// <summary>
/// Per-user hardcore phone lock configuration (values as data; defaults disabled).
/// </summary>
[BsonIgnoreExtraElements]
public class PhoneLockConfig : EntityBase
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    [BsonElement("strictMode")]
    public bool StrictMode { get; set; }

    [BsonElement("timezone")]
    public string Timezone { get; set; } = "Europe/Athens";

    [BsonElement("allowlist")]
    public List<PhoneLockAllowlistEntry> Allowlist { get; set; } = PhoneLockDefaults.DefaultAllowlist();

    [BsonElement("bedtime")]
    public PhoneLockScheduleWindow Bedtime { get; set; } = PhoneLockDefaults.DefaultBedtime();

    [BsonElement("morningUntilChecklist")]
    public PhoneLockToggleSchedule MorningUntilChecklist { get; set; } = PhoneLockDefaults.DefaultMorning();

    [BsonElement("onTrack")]
    public OnTrackSettings OnTrack { get; set; } = PhoneLockDefaults.DefaultOnTrack();

    [BsonElement("dailyCaps")]
    public List<DailyAppCap> DailyCaps { get; set; } = new();

    [BsonElement("dailyCapResetTime")]
    public string DailyCapResetTime { get; set; } = "04:00";

    [BsonElement("emergency")]
    public EmergencyEscapeSettings Emergency { get; set; } = PhoneLockDefaults.DefaultEmergency();

    [BsonElement("activeLock")]
    public ActiveLockState? ActiveLock { get; set; }
}

[BsonIgnoreExtraElements]
public class PhoneLockAllowlistEntry
{
    [BsonElement("packageName")]
    public string PackageName { get; set; } = string.Empty;

    [BsonElement("label")]
    public string Label { get; set; } = string.Empty;

    [BsonElement("builtin")]
    public bool Builtin { get; set; }
}

[BsonIgnoreExtraElements]
public class PhoneLockScheduleWindow
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Minutes from local midnight (0–1439).</summary>
    [BsonElement("startMinutes")]
    public int StartMinutes { get; set; }

    [BsonElement("endMinutes")]
    public int EndMinutes { get; set; }

    /// <summary>0=Sun … 6=Sat; empty = every day.</summary>
    [BsonElement("activeDays")]
    public List<int> ActiveDays { get; set; } = new();
}

[BsonIgnoreExtraElements]
public class PhoneLockToggleSchedule
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Optional window start (minutes). Morning lock applies from this time until checklist done.</summary>
    [BsonElement("startMinutes")]
    public int StartMinutes { get; set; } = 0;

    [BsonElement("endMinutes")]
    public int EndMinutes { get; set; } = 12 * 60;
}

[BsonIgnoreExtraElements]
public class OnTrackSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    [BsonElement("startMinutes")]
    public int StartMinutes { get; set; } = 9 * 60;

    [BsonElement("endMinutes")]
    public int EndMinutes { get; set; } = 19 * 60;

    /// <summary>Default Mon–Sat (1–6).</summary>
    [BsonElement("activeDays")]
    public List<int> ActiveDays { get; set; } = new() { 1, 2, 3, 4, 5, 6 };

    [BsonElement("intervalMinutes")]
    public int IntervalMinutes { get; set; } = 30;

    [BsonElement("missThreshold")]
    public int MissThreshold { get; set; } = 2;

    [BsonElement("lockMinutesAfterMiss")]
    public int LockMinutesAfterMiss { get; set; } = 30;

    /// <summary>Seconds before unanswered prompt counts as miss.</summary>
    [BsonElement("missAfterSeconds")]
    public int MissAfterSeconds { get; set; } = 90;
}

[BsonIgnoreExtraElements]
public class DailyAppCap
{
    [BsonElement("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [BsonElement("packageName")]
    public string PackageName { get; set; } = string.Empty;

    [BsonElement("label")]
    public string Label { get; set; } = string.Empty;

    [BsonElement("minutesPerDay")]
    public int MinutesPerDay { get; set; }
}

[BsonIgnoreExtraElements]
public class EmergencyEscapeSettings
{
    [BsonElement("holdSeconds")]
    public int HoldSeconds { get; set; } = 8;

    /// <summary>High-friction code; empty disables code step (hold still required).</summary>
    [BsonElement("code")]
    public string Code { get; set; } = "7291";
}

[BsonIgnoreExtraElements]
public class ActiveLockState
{
    [BsonElement("active")]
    public bool Active { get; set; }

    [BsonElement("reason")]
    public string Reason { get; set; } = string.Empty;

    [BsonElement("source")]
    public string Source { get; set; } = string.Empty;

    [BsonElement("startedAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime StartedAtUtc { get; set; }

    [BsonElement("endsAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime? EndsAtUtc { get; set; }

    [BsonElement("untilChecklistDone")]
    public bool UntilChecklistDone { get; set; }

    [BsonElement("manualOverrideUnlock")]
    public bool ManualOverrideUnlock { get; set; }
}

public static class PhoneLockDefaults
{
    public static List<PhoneLockAllowlistEntry> DefaultAllowlist() => new()
    {
        new() { PackageName = "com.pos.mobile", Label = "Anchor", Builtin = true },
        new() { PackageName = "com.google.android.dialer", Label = "Phone", Builtin = true },
        new() { PackageName = "com.samsung.android.dialer", Label = "Phone (Samsung)", Builtin = true },
        new() { PackageName = "com.android.dialer", Label = "Phone (AOSP)", Builtin = true },
        new() { PackageName = "com.android.phone", Label = "Phone system", Builtin = true },
        new() { PackageName = "com.android.server.telecom", Label = "Telecom", Builtin = true },
        new() { PackageName = "com.android.contacts", Label = "Contacts", Builtin = true },
        new() { PackageName = "com.samsung.android.contacts", Label = "Contacts (Samsung)", Builtin = true },
        new() { PackageName = "com.google.android.contacts", Label = "Contacts (Google)", Builtin = true },
        new() { PackageName = "com.android.emergency", Label = "Emergency", Builtin = true },
        new() { PackageName = "com.google.android.apps.safetyhub", Label = "Personal Safety", Builtin = true },
        new() { PackageName = "com.android.systemui", Label = "System UI", Builtin = true },
        new() { PackageName = "com.android.incallui", Label = "In-call UI", Builtin = true },
    };

    public static PhoneLockScheduleWindow DefaultBedtime() => new()
    {
        Enabled = false,
        StartMinutes = 0,
        EndMinutes = 7 * 60 + 15,
        ActiveDays = new()
    };

    public static PhoneLockToggleSchedule DefaultMorning() => new()
    {
        Enabled = false,
        StartMinutes = 0,
        EndMinutes = 12 * 60
    };

    public static OnTrackSettings DefaultOnTrack() => new()
    {
        Enabled = false,
        StartMinutes = 9 * 60,
        EndMinutes = 19 * 60,
        ActiveDays = new() { 1, 2, 3, 4, 5, 6 },
        IntervalMinutes = 30,
        MissThreshold = 2,
        LockMinutesAfterMiss = 30,
        MissAfterSeconds = 90
    };

    public static EmergencyEscapeSettings DefaultEmergency() => new()
    {
        HoldSeconds = 8,
        Code = "7291"
    };
}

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

    [BsonElement("physicalKey")]
    public PhysicalKeySettings PhysicalKey { get; set; } = PhoneLockDefaults.DefaultPhysicalKey();

    [BsonElement("coolingOff")]
    public CoolingOffSettings CoolingOff { get; set; } = PhoneLockDefaults.DefaultCoolingOff();

    [BsonElement("emergencyPass")]
    public EmergencyPassSettings EmergencyPass { get; set; } = PhoneLockDefaults.DefaultEmergencyPass();

    [BsonElement("missionAlarm")]
    public MissionAlarmSettings MissionAlarm { get; set; } = PhoneLockDefaults.DefaultMissionAlarm();

    [BsonElement("focusSession")]
    public FocusSessionSettings FocusSession { get; set; } = PhoneLockDefaults.DefaultFocusSession();

    [BsonElement("friction")]
    public FrictionSettings Friction { get; set; } = PhoneLockDefaults.DefaultFriction();

    [BsonElement("habitPrice")]
    public HabitPriceSettings HabitPrice { get; set; } = PhoneLockDefaults.DefaultHabitPrice();

    [BsonElement("windDown")]
    public WindDownSettings WindDown { get; set; } = PhoneLockDefaults.DefaultWindDown();

    [BsonElement("activeLock")]
    public ActiveLockState? ActiveLock { get; set; }

    /// <summary>Active focus session mirrored for offline clients.</summary>
    [BsonElement("activeFocus")]
    public ActiveFocusState? ActiveFocus { get; set; }

    /// <summary>Mission alarm acknowledgement for today (local date).</summary>
    [BsonElement("missionAlarmAckLocalDate")]
    public string? MissionAlarmAckLocalDate { get; set; }

    [BsonElement("missionAlarmRinging")]
    public bool MissionAlarmRinging { get; set; }

    /// <summary>Play install block + auto-remove. Null on legacy docs; seeded on read.</summary>
    [BsonElement("bannedInstall")]
    public BannedInstallSettings? BannedInstall { get; set; }

    /// <summary>Chrome adult-site block. Null on legacy docs; seeded on read.</summary>
    [BsonElement("adultBlock")]
    public AdultBlockSettings? AdultBlock { get; set; }

    /// <summary>Network adult filter via Private DNS. Null on legacy docs; seeded on read.</summary>
    [BsonElement("privateDns")]
    public PrivateDnsSettings? PrivateDns { get; set; }

    /// <summary>Emergency override chord / pause / permanent release. Cooling-off protected.</summary>
    [BsonElement("overrideExit")]
    public OverrideExitSettings? OverrideExit { get; set; }

    /// <summary>Apps that show the Urge Rescue / Motivation / Random overlay. Null on legacy docs; seeded on read.</summary>
    [BsonElement("problematicApps")]
    public ProblematicAppsSettings? ProblematicApps { get; set; }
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

[BsonIgnoreExtraElements]
public class ActiveFocusState
{
    [BsonElement("sessionId")]
    public string SessionId { get; set; } = string.Empty;

    [BsonElement("active")]
    public bool Active { get; set; }

    [BsonElement("startedAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime StartedAtUtc { get; set; }

    [BsonElement("endsAtUtc")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime EndsAtUtc { get; set; }

    [BsonElement("minutes")]
    public int Minutes { get; set; }
}

[BsonIgnoreExtraElements]
public class PhysicalKeySettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    /// <summary>When true, ending lock early / loosening requires a registered key.</summary>
    [BsonElement("requireForUnlock")]
    public bool RequireForUnlock { get; set; } = true;

    [BsonElement("requireForLoosen")]
    public bool RequireForLoosen { get; set; } = true;

    /// <summary>Hold+code remains available only as bug escape when true.</summary>
    [BsonElement("allowEmergencyEscape")]
    public bool AllowEmergencyEscape { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class CoolingOffSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    [BsonElement("days")]
    public int Days { get; set; } = 7;
}

[BsonIgnoreExtraElements]
public class EmergencyPassSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    [BsonElement("minutes")]
    public int Minutes { get; set; } = 15;

    [BsonElement("perWeek")]
    public int PerWeek { get; set; } = 1;
}

[BsonIgnoreExtraElements]
public class MissionAlarmSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    [BsonElement("alarmMinutes")]
    public int AlarmMinutes { get; set; } = 7 * 60 + 15; // 07:15

    [BsonElement("reRingMinutes")]
    public int ReRingMinutes { get; set; } = 5;

    [BsonElement("soundSeconds")]
    public int SoundSeconds { get; set; } = 8;
}

[BsonIgnoreExtraElements]
public class FocusSessionSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    [BsonElement("defaultMinutes")]
    public int DefaultMinutes { get; set; } = 30;
}

[BsonIgnoreExtraElements]
public class FrictionSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    [BsonElement("baseWaitSeconds")]
    public int BaseWaitSeconds { get; set; } = 5;

    [BsonElement("incrementSeconds")]
    public int IncrementSeconds { get; set; } = 5;

    [BsonElement("maxWaitSeconds")]
    public int MaxWaitSeconds { get; set; } = 60;

    [BsonElement("frictionPackages")]
    public List<string> FrictionPackages { get; set; } = new();

    [BsonElement("dailyDeviceUnlockCap")]
    public int DailyDeviceUnlockCap { get; set; } = 40;

    [BsonElement("dailyAppOpenCap")]
    public int DailyAppOpenCap { get; set; } = 12;

    [BsonElement("enforceCaps")]
    public bool EnforceCaps { get; set; } = true;
}

[BsonIgnoreExtraElements]
public class HabitPriceSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    [BsonElement("bedtimeEarlierMinutes")]
    public int BedtimeEarlierMinutes { get; set; } = 30;

    [BsonElement("capsPercentReduction")]
    public int CapsPercentReduction { get; set; } = 20;

    [BsonElement("eodMinutes")]
    public int EodMinutes { get; set; } = 23 * 60; // 23:00 local
}

[BsonIgnoreExtraElements]
public class WindDownSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; }

    [BsonElement("startMinutes")]
    public int StartMinutes { get; set; } = 23 * 60 + 30; // 23:30

    [BsonElement("endMinutes")]
    public int EndMinutes { get; set; } = 7 * 60 + 15; // until morning default

    [BsonElement("dnd")]
    public bool Dnd { get; set; } = true;

    [BsonElement("dim")]
    public bool Dim { get; set; } = true;

    [BsonElement("greyscale")]
    public bool Greyscale { get; set; } = true;

    [BsonElement("dimBrightness")]
    public float DimBrightness { get; set; } = 0.15f;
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

    public static PhysicalKeySettings DefaultPhysicalKey() => new()
    {
        Enabled = false,
        RequireForUnlock = true,
        RequireForLoosen = true,
        AllowEmergencyEscape = true
    };

    public static CoolingOffSettings DefaultCoolingOff() => new()
    {
        Enabled = false,
        Days = 7
    };

    public static EmergencyPassSettings DefaultEmergencyPass() => new()
    {
        Enabled = false,
        Minutes = 15,
        PerWeek = 1
    };

    public static MissionAlarmSettings DefaultMissionAlarm() => new()
    {
        Enabled = false,
        AlarmMinutes = 7 * 60 + 15,
        ReRingMinutes = 5,
        SoundSeconds = 8
    };

    public static FocusSessionSettings DefaultFocusSession() => new()
    {
        Enabled = false,
        DefaultMinutes = 30
    };

    public static FrictionSettings DefaultFriction() => new()
    {
        Enabled = false,
        BaseWaitSeconds = 5,
        IncrementSeconds = 5,
        MaxWaitSeconds = 60,
        FrictionPackages = new(),
        DailyDeviceUnlockCap = 40,
        DailyAppOpenCap = 12,
        EnforceCaps = true
    };

    public static HabitPriceSettings DefaultHabitPrice() => new()
    {
        Enabled = false,
        BedtimeEarlierMinutes = 30,
        CapsPercentReduction = 20,
        EodMinutes = 23 * 60
    };

    public static WindDownSettings DefaultWindDown() => new()
    {
        Enabled = false,
        StartMinutes = 23 * 60 + 30,
        EndMinutes = 7 * 60 + 15,
        Dnd = true,
        Dim = true,
        Greyscale = true,
        DimBrightness = 0.15f
    };
}
